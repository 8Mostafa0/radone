using RadOne.Domain.Enums;
using RadOne.Domain.Primitives;

namespace RadOne.Domain.Entities;

/// <summary>مرحله گردش تأیید سند.</summary>
public enum ApprovalStepStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
    Skipped = 3
}

/// <summary>سطح تعریف‌شده تأیید (مثلاً حسابدار سپس مدیر).</summary>
public class ApprovalLevel : Entity
{
    public long CompanyId { get; private set; }
    public int LevelNo { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string? RequiredRole { get; private set; }
    public bool IsActive { get; private set; } = true;

    private ApprovalLevel() { }

    public static ApprovalLevel Create(long companyId, int levelNo, string title, string? requiredRole = null)
    {
        if (levelNo < 1)
            throw new DomainException(
                Errors.ErrorCodes.NotAuthorized, "شماره سطح باید مثبت باشد.");
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException(
                Errors.ErrorCodes.NotAuthorized, "عنوان سطح الزامی است.");

        return new ApprovalLevel
        {
            CompanyId = companyId,
            LevelNo = levelNo,
            Title = title.Trim(),
            RequiredRole = requiredRole
        };
    }

    public void Deactivate() => IsActive = false;
}

/// <summary>وضعیت یک سند در گردش تأیید.</summary>
public enum ApprovalState
{
    NotRequired = 0,
    Awaiting = 1,
    Approved = 2,
    Rejected = 3
}

/// <summary>رکورد گردش تأیید یک سند.</summary>
public class ApprovalFlow : Entity
{
    public long CompanyId { get; private set; }
    public long VoucherId { get; private set; }
    public ApprovalState State { get; private set; } = ApprovalState.Awaiting;
    public string? RejectReason { get; private set; }
    public long CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; private set; }

    private readonly List<ApprovalStep> _steps = new();
    public IReadOnlyCollection<ApprovalStep> Steps => _steps.AsReadOnly();

    private ApprovalFlow() { }

    public static ApprovalFlow Create(long companyId, long voucherId, long createdBy,
        IReadOnlyList<ApprovalLevel> levels)
    {
        if (levels.Count == 0)
            throw new DomainException(
                Errors.ErrorCodes.NotAuthorized,
                "سطوح تأیید تعریف نشده است.");

        var flow = new ApprovalFlow
        {
            CompanyId = companyId,
            VoucherId = voucherId,
            CreatedBy = createdBy
        };

        foreach (var level in levels.OrderBy(l => l.LevelNo))
        {
            flow._steps.Add(ApprovalStep.Create(flow, level));
        }

        return flow;
    }

    public ApprovalStep? CurrentStep =>
        _steps.Where(s => s.Status == ApprovalStepStatus.Pending)
              .OrderBy(s => s.LevelNo)
              .FirstOrDefault();

    public bool IsCompleted => State == ApprovalState.Approved || State == ApprovalState.Rejected;

    /// <summary>تأیید مرحله جاری توسط کاربر.</summary>
    public void Approve(long actorUserId, string? actorRole, DateTimeOffset? at = null)
    {
        if (State == ApprovalState.Rejected)
            throw new DomainException(
                Errors.ErrorCodes.InvalidTransition, "سند رد شده است.");
        if (State == ApprovalState.Approved)
            throw new DomainException(
                Errors.ErrorCodes.InvalidTransition, "سند قبلاً تأیید شده است.");

        var step = CurrentStep
            ?? throw new DomainException(
                Errors.ErrorCodes.InvalidTransition, "مرحله‌ای در انتظار نیست.");

        if (step.RequiredRole is not null &&
            actorRole is not null &&
            !string.Equals(step.RequiredRole, actorRole, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(actorRole, "SYSTEM_ADMIN", StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException(
                Errors.ErrorCodes.NotAuthorized,
                $"این مرحله نیاز به نقش «{step.RequiredRole}» دارد.");
        }

        step.Approve(actorUserId, at);

        if (_steps.All(s => s.Status != ApprovalStepStatus.Pending))
        {
            State = ApprovalState.Approved;
            CompletedAt = at ?? DateTimeOffset.UtcNow;
        }
    }

    /// <summary>رد سند در مرحله جاری — بقیه مراحل لغو می‌شوند.</summary>
    public void Reject(long actorUserId, string reason, DateTimeOffset? at = null)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException(
                Errors.ErrorCodes.NotAuthorized, "دلیل رد الزامی است.");
        if (IsCompleted)
            throw new DomainException(
                Errors.ErrorCodes.InvalidTransition, "گردش قبلاً پایان یافته.");

        var step = CurrentStep
            ?? throw new DomainException(
                Errors.ErrorCodes.InvalidTransition, "مرحله‌ای در انتظار نیست.");

        step.Reject(actorUserId, reason, at);

        foreach (var s in _steps.Where(x => x.Status == ApprovalStepStatus.Pending))
            s.Skip();

        State = ApprovalState.Rejected;
        RejectReason = reason;
        CompletedAt = at ?? DateTimeOffset.UtcNow;
    }
}

public class ApprovalStep : Entity
{
    public long ApprovalFlowId { get; private set; }
    public int LevelNo { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string? RequiredRole { get; private set; }
    public ApprovalStepStatus Status { get; private set; } = ApprovalStepStatus.Pending;
    public long? ActorUserId { get; private set; }
    public DateTimeOffset? ActionAt { get; private set; }
    public string? Comment { get; private set; }

    private ApprovalStep() { }

    internal static ApprovalStep Create(ApprovalFlow flow, ApprovalLevel level) => new()
    {
        ApprovalFlowId = flow.Id,
        LevelNo = level.LevelNo,
        Title = level.Title,
        RequiredRole = level.RequiredRole
    };

    internal void Approve(long actorUserId, DateTimeOffset? at)
    {
        Status = ApprovalStepStatus.Approved;
        ActorUserId = actorUserId;
        ActionAt = at ?? DateTimeOffset.UtcNow;
    }

    internal void Reject(long actorUserId, string reason, DateTimeOffset? at)
    {
        Status = ApprovalStepStatus.Rejected;
        ActorUserId = actorUserId;
        ActionAt = at ?? DateTimeOffset.UtcNow;
        Comment = reason;
    }

    internal void Skip() => Status = ApprovalStepStatus.Skipped;
}
