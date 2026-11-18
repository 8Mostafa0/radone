using RadOne.Domain.Enums;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Domain.Entities;

public class FiscalYear : Entity
{
    public long CompanyId { get; private set; }
    public string Label { get; private set; } = string.Empty;
    public SolarDate StartDate { get; private set; }
    public SolarDate EndDate { get; private set; }
    public FiscalYearStatus Status { get; private set; } = FiscalYearStatus.Future;

    private readonly List<FiscalYearEvent> _events = new();
    public IReadOnlyCollection<FiscalYearEvent> Events => _events.AsReadOnly();

    private FiscalYear() { }

    public static FiscalYear Create(long companyId, string label, SolarDate start, SolarDate end)
    {
        if (companyId <= 0)
            throw new DomainException(ErrorCodes.CompanyNameRequired, "شرکت نامعتبر است.");
        if (string.IsNullOrWhiteSpace(label))
            throw new DomainException(ErrorCodes.FiscalYearLabelRequired, "برچسب سال مالی الزامی است.");
        if (end <= start)
            throw new DomainException(ErrorCodes.FiscalYearRangeInvalid, "پایان سال باید بعد از شروع آن باشد.");

        return new FiscalYear
        {
            CompanyId = companyId,
            Label = label.Trim(),
            StartDate = start,
            EndDate = end,
            Status = FiscalYearStatus.Future
        };
    }

    public bool Contains(SolarDate date) => date >= StartDate && date <= EndDate;

    /// <summary>فقط سال فعال یا در حال بازگشایی (Reopened) اجازه ثبت سند دارد.</summary>
    public bool AllowsVoucherEntry =>
        Status is FiscalYearStatus.Active or FiscalYearStatus.Reopened;

    /// <summary>فعال‌سازی: فقط از Future یا (پس از اتمام کار) با شرط تک‌فعالی.</summary>
    public void Activate(long actorUserId, bool anotherActiveExists, DateTimeOffset? at = null)
    {
        if (anotherActiveExists && Status != FiscalYearStatus.Active)
            throw new DomainException(ErrorCodes.AnotherYearIsActive,
                "سال دیگری فعال است. ابتدا آن را ببندید یا به‌صورت موقت ببندید.");

        var from = Status;
        if (from is not (FiscalYearStatus.Future or FiscalYearStatus.TemporarilyClosed or FiscalYearStatus.Active))
            throw new DomainException(ErrorCodes.CannotActivateFromStatus,
                "از این وضعیت امکان فعال‌سازی نیست.");

        Status = FiscalYearStatus.Active;
        _events.Add(FiscalYearEvent.Record(this, from, Status, actorUserId, null, at));
    }

    /// <summary>بستن قطعی سال فعال.</summary>
    public void Close(long actorUserId, string? reason = null, DateTimeOffset? at = null)
    {
        if (Status != FiscalYearStatus.Active && Status != FiscalYearStatus.Reopened && Status != FiscalYearStatus.TemporarilyClosed)
            throw new DomainException(ErrorCodes.CannotCloseInactiveYear,
                "فقط سال فعال، بازشده یا موقتاً بسته قابل بستن است.");

        var from = Status;
        Status = FiscalYearStatus.Closed;
        _events.Add(FiscalYearEvent.Record(this, from, Status, actorUserId, reason, at));
    }

    /// <summary>بستن موقت سال فعال — گام ۱ بازگشایی.</summary>
    public void TemporarilyClose(long actorUserId, string? reason = null, DateTimeOffset? at = null)
    {
        if (Status != FiscalYearStatus.Active)
            throw new DomainException(ErrorCodes.CannotCloseInactiveYear,
                "فقط سال فعال قابل بستن موقت است.");

        var from = Status;
        Status = FiscalYearStatus.TemporarilyClosed;
        _events.Add(FiscalYearEvent.Record(this, from, Status, actorUserId, reason, at));
    }

    /// <summary>بازگشایی سال بسته — فقط مدیر؛ گام ۲.</summary>
    public void Reopen(long actorUserId, string reason, DateTimeOffset? at = null)
    {
        if (Status != FiscalYearStatus.Closed)
            throw new DomainException(ErrorCodes.CannotReopenFromStatus,
                "فقط سال بسته قابل بازگشایی است.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException(ErrorCodes.NotAuthorized, "دلیل بازگشایی الزامی است.");

        var from = Status;
        Status = FiscalYearStatus.Reopened;
        _events.Add(FiscalYearEvent.Record(this, from, Status, actorUserId, reason, at));
    }

    /// <summary>بازگشت از TemporarilyClosed به Active — گام ۵ بازگشایی.</summary>
    public void ReactivateFromTempClose(long actorUserId, DateTimeOffset? at = null)
    {
        if (Status != FiscalYearStatus.TemporarilyClosed)
            throw new DomainException(ErrorCodes.InvalidTransition,
                "این گام فقط برای سال موقتاً بسته مجاز است.");

        var from = Status;
        Status = FiscalYearStatus.Active;
        _events.Add(FiscalYearEvent.Record(this, from, Status, actorUserId, null, at));
    }

    public IReadOnlyList<FiscalYearEvent> History() =>
        _events.OrderByDescending(e => e.OccurredAt).ToList();
}

public class FiscalYearEvent : Entity
{
    public long FiscalYearId { get; private set; }
    public long CompanyId { get; private set; }
    public FiscalYearStatus FromStatus { get; private set; }
    public FiscalYearStatus ToStatus { get; private set; }
    public long ActorUserId { get; private set; }
    public string? Reason { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }

    private FiscalYearEvent() { }

    public static FiscalYearEvent Record(
        FiscalYear fy,
        FiscalYearStatus from,
        FiscalYearStatus to,
        long actorUserId,
        string? reason,
        DateTimeOffset? at)
    {
        return new FiscalYearEvent
        {
            FiscalYearId = fy.Id,
            CompanyId = fy.CompanyId,
            FromStatus = from,
            ToStatus = to,
            ActorUserId = actorUserId,
            Reason = reason,
            OccurredAt = at ?? DateTimeOffset.UtcNow
        };
    }
}
