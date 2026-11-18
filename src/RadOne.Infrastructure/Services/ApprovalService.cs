using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.Domain.Entities;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Infrastructure.Services;

public sealed class ApprovalService : IApprovalService
{
    private readonly Data.RadOneDbContext _db;
    private readonly Audit.IAuditWriter _audit;

    public ApprovalService(Data.RadOneDbContext db, Audit.IAuditWriter audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<IReadOnlyList<ApprovalLevelDto>> GetLevelsAsync(long companyId, CancellationToken ct = default)
    {
        var list = await _db.Set<ApprovalLevel>().AsNoTracking()
            .Where(l => l.CompanyId == companyId)
            .OrderBy(l => l.LevelNo)
            .ToListAsync(ct);
        return list.Select(MapLevel).ToList();
    }

    public async Task<ApprovalLevelDto> AddLevelAsync(CreateApprovalLevelRequest request, CancellationToken ct = default)
    {
        var exists = await _db.Set<ApprovalLevel>().AnyAsync(
            l => l.CompanyId == request.CompanyId && l.LevelNo == request.LevelNo, ct);
        if (exists)
            throw new DomainException(ErrorCodes.NotAuthorized,
                $"سطح {request.LevelNo} قبلاً تعریف شده است.");

        var level = ApprovalLevel.Create(
            request.CompanyId, request.LevelNo, request.Title, request.RequiredRole);
        _db.Set<ApprovalLevel>().Add(level);
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("APPROVAL_LEVEL_ADD", "ApprovalLevel", level.Id,
            null, null, request.CompanyId,
            after: new { level.LevelNo, level.Title, level.RequiredRole });

        return MapLevel(level);
    }

    public async Task RemoveLevelAsync(long levelId, CancellationToken ct = default)
    {
        var level = await _db.Set<ApprovalLevel>().FirstAsync(l => l.Id == levelId, ct);
        level.Deactivate();
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync("APPROVAL_LEVEL_REMOVE", "ApprovalLevel", levelId,
            null, null, level.CompanyId);
    }

    public async Task<ApprovalFlowDto> StartFlowAsync(long voucherId, long actorUserId, CancellationToken ct = default)
    {
        var existing = await GetFlowEntityAsync(voucherId, ct);
        if (existing is not null)
            return await MapFlowAsync(existing, actorUserId, null, ct);

        var voucher = await _db.Vouchers.FirstAsync(v => v.Id == voucherId, ct);
        var levels = await _db.Set<ApprovalLevel>().AsNoTracking()
            .Where(l => l.CompanyId == voucher.CompanyId && l.IsActive)
            .OrderBy(l => l.LevelNo)
            .ToListAsync(ct);

        if (levels.Count == 0)
            throw new DomainException(ErrorCodes.NotAuthorized,
                "ابتدا سطوح تأیید را برای این شرکت تعریف کنید.");

        var flow = ApprovalFlow.Create(voucher.CompanyId, voucherId, actorUserId, levels);
        _db.Set<ApprovalFlow>().Add(flow);
        await _db.SaveChangesAsync(ct);

        // ذخیره مراحل (EF از طریق navigation)
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("APPROVAL_START", "ApprovalFlow", flow.Id,
            actorUserId, null, voucher.CompanyId,
            after: new { voucher.VoucherNoText, Steps = levels.Count });

        return await MapFlowAsync(flow, actorUserId, null, ct);
    }

    public async Task<ApprovalFlowDto?> GetFlowAsync(long voucherId, CancellationToken ct = default)
    {
        var flow = await GetFlowEntityAsync(voucherId, ct);
        return flow is null ? null : await MapFlowAsync(flow, null, null, ct);
    }

    public async Task<ApprovalFlowDto> ApproveAsync(ApprovalActionRequest request, CancellationToken ct = default)
    {
        var flow = await LoadFlowWithStepsAsync(request.VoucherId, ct)
            ?? throw new DomainException(ErrorCodes.InvalidTransition, "گردش تأییدی برای این سند نیست.");

        flow.Approve(request.ActorUserId, request.ActorRole);
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("APPROVAL_APPROVE", "ApprovalFlow", flow.Id,
            request.ActorUserId, null, flow.CompanyId,
            after: new { State = flow.State.ToString() });

        return await MapFlowAsync(flow, request.ActorUserId, request.ActorRole, ct);
    }

    public async Task<ApprovalFlowDto> RejectAsync(ApprovalActionRequest request, string reason, CancellationToken ct = default)
    {
        var flow = await LoadFlowWithStepsAsync(request.VoucherId, ct)
            ?? throw new DomainException(ErrorCodes.InvalidTransition, "گردش تأییدی برای این سند نیست.");

        flow.Reject(request.ActorUserId, reason);
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("APPROVAL_REJECT", "ApprovalFlow", flow.Id,
            request.ActorUserId, null, flow.CompanyId,
            after: new { State = flow.State.ToString(), Reason = reason });

        return await MapFlowAsync(flow, request.ActorUserId, request.ActorRole, ct);
    }

    private async Task<ApprovalFlow?> GetFlowEntityAsync(long voucherId, CancellationToken ct) =>
        await _db.Set<ApprovalFlow>().AsNoTracking()
            .FirstOrDefaultAsync(f => f.VoucherId == voucherId, ct);

    private async Task<ApprovalFlow?> LoadFlowWithStepsAsync(long voucherId, CancellationToken ct)
    {
        var flow = await _db.Set<ApprovalFlow>()
            .Include(f => f.Steps)
            .FirstOrDefaultAsync(f => f.VoucherId == voucherId, ct);
        return flow;
    }

    private static ApprovalLevelDto MapLevel(ApprovalLevel l) =>
        new(l.Id, l.LevelNo, l.Title, l.RequiredRole, l.IsActive);

    private async Task<ApprovalFlowDto> MapFlowAsync(
        ApprovalFlow flow, long? actorUserId, string? actorRole, CancellationToken ct)
    {
        var voucherNo = await _db.Vouchers.AsNoTracking()
            .Where(v => v.Id == flow.VoucherId)
            .Select(v => v.VoucherNoText)
            .FirstOrDefaultAsync(ct) ?? "?";

        var userIds = flow.Steps.Where(s => s.ActorUserId != null)
            .Select(s => s.ActorUserId!.Value).Distinct().ToList();
        var users = userIds.Count == 0
            ? new Dictionary<long, string>()
            : await _db.Users.AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        var steps = flow.Steps.OrderBy(s => s.LevelNo).Select(s =>
        {
            string? name = null;
            if (s.ActorUserId is long uid)
                users.TryGetValue(uid, out name);
            return new ApprovalStepDto(
                s.LevelNo, s.Title, s.RequiredRole, s.Status.ToString(),
                name, s.ActionAt, s.Comment);
        }).ToList();

        var current = flow.CurrentStep;
        var canApprove = !flow.IsCompleted && current is not null &&
                         (actorRole is null ||
                          current.RequiredRole is null ||
                          string.Equals(current.RequiredRole, actorRole, StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(actorRole, "SYSTEM_ADMIN", StringComparison.OrdinalIgnoreCase));

        return new ApprovalFlowDto(
            flow.Id, flow.VoucherId, voucherNo, flow.State.ToString(),
            flow.RejectReason, steps, canApprove, !flow.IsCompleted);
    }
}

public sealed class ApprovalLevelConfiguration :
    Microsoft.EntityFrameworkCore.IEntityTypeConfiguration<ApprovalLevel>
{
    public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<ApprovalLevel> b)
    {
        b.ToTable("approval_levels");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.CompanyId).IsRequired();
        b.Property(x => x.LevelNo).IsRequired();
        b.Property(x => x.Title).HasMaxLength(128).IsRequired();
        b.Property(x => x.RequiredRole).HasMaxLength(32);
        b.Property(x => x.IsActive).HasDefaultValue(true);
        b.HasIndex(x => new { x.CompanyId, x.LevelNo }).IsUnique();
    }
}

public sealed class ApprovalFlowConfiguration :
    Microsoft.EntityFrameworkCore.IEntityTypeConfiguration<ApprovalFlow>
{
    public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<ApprovalFlow> b)
    {
        b.ToTable("approval_flows");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.CompanyId).IsRequired();
        b.Property(x => x.VoucherId).IsRequired();
        b.HasIndex(x => x.VoucherId).IsUnique();
        b.Property(x => x.State).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.RejectReason).HasMaxLength(512);

        b.HasMany(f => f.Steps)
            .WithOne()
            .HasForeignKey("ApprovalFlowId")
            .OnDelete(DeleteBehavior.Cascade);
        b.Navigation(f => f.Steps).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Ignore(f => f.CurrentStep);
        b.Ignore(f => f.IsCompleted);
    }
}

public sealed class ApprovalStepConfiguration :
    Microsoft.EntityFrameworkCore.IEntityTypeConfiguration<ApprovalStep>
{
    public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<ApprovalStep> b)
    {
        b.ToTable("approval_steps");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.LevelNo).IsRequired();
        b.Property(x => x.Title).HasMaxLength(128).IsRequired();
        b.Property(x => x.RequiredRole).HasMaxLength(32);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Comment).HasMaxLength(512);
        b.HasIndex("ApprovalFlowId");
    }
}
