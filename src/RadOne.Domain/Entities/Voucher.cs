using RadOne.Domain.Enums;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Domain.Entities;

public class Voucher : Entity
{
    public long CompanyId { get; private set; }
    public long FiscalYearId { get; private set; }
    public long VoucherNo { get; private set; }
    public string VoucherNoText { get; private set; } = string.Empty;
    public SolarDate VoucherDate { get; private set; }
    public VoucherKind Kind { get; private set; } = VoucherKind.Normal;
    public VoucherState State { get; private set; } = VoucherState.Draft;
    public string? Description { get; private set; }
    public Money TotalDebit { get; private set; } = Money.Zero;
    public Money TotalCredit { get; private set; } = Money.Zero;
    public long? ReferenceVoucherId { get; private set; }
    public long CreatedBy { get; private set; }
    public long? PostedBy { get; private set; }
    public DateTimeOffset? PostedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? DeletedAt { get; private set; }
    public string Origin { get; private set; } = "Manual"; // Manual | Auto

    private readonly List<VoucherLine> _lines = new();
    public IReadOnlyCollection<VoucherLine> Lines => _lines.AsReadOnly();

    private Voucher() { }

    public static Voucher CreateDraft(
        long companyId,
        long fiscalYearId,
        SolarDate date,
        long createdBy,
        VoucherKind kind = VoucherKind.Normal,
        string? description = null,
        long? referenceVoucherId = null,
        string origin = "Manual")
    {
        if (companyId <= 0)
            throw new DomainException(ErrorCodes.CompanyNameRequired, "شرکت نامعتبر است.");
        if (kind == VoucherKind.Correction && referenceVoucherId is null)
            throw new DomainException(ErrorCodes.VoucherCorrectionNeedsReference,
                "سند اصلاحی باید به سند مرجع متصل باشد.");

        return new Voucher
        {
            CompanyId = companyId,
            FiscalYearId = fiscalYearId,
            VoucherDate = date,
            Kind = kind,
            Description = description?.Trim(),
            ReferenceVoucherId = referenceVoucherId,
            CreatedBy = createdBy,
            Origin = origin
        };
    }

    public void AssignNumber(long number, string text)
    {
        if (State != VoucherState.Draft)
            throw new DomainException(ErrorCodes.VoucherStateInvalid,
                "شماره فقط به سند موقت تعلق می‌گیرد.");
        if (number <= 0)
            throw new DomainException(ErrorCodes.VoucherNumberTaken, "شماره سند نامعتبر است.");
        VoucherNo = number;
        VoucherNoText = text;
    }

    public VoucherLine AddLine(long accountId, Money debit, Money credit, long? partyId = null, string? description = null)
    {
        if (State != VoucherState.Draft)
            throw new DomainException(ErrorCodes.VoucherStateInvalid,
                "ویرایش ردیف فقط در سند موقت ممکن است.");
        if (accountId <= 0)
            throw new DomainException(ErrorCodes.AccountCodeRequired, "حساب انتخاب نشده است.");
        if (debit.Value < 0 || credit.Value < 0)
            throw new DomainException(ErrorCodes.VoucherLineNegative, "مبلغ نمی‌تواند منفی باشد.");
        if (!debit.IsZero && !credit.IsZero)
            throw new DomainException(ErrorCodes.VoucherLineBothSides,
                "در یک ردیف نمی‌توان هم بدهکار و هم بستانکار داشت.");
        if (debit.IsZero && credit.IsZero)
            throw new DomainException(ErrorCodes.VoucherLineNoSide,
                "مبلغ بدهکار یا بستانکار را وارد کنید.");

        var line = VoucherLine.Create(Id, _lines.Count + 1, accountId, debit, credit, partyId, description);
        _lines.Add(line);
        RecalculateTotals();
        UpdatedAt = DateTimeOffset.UtcNow;
        return line;
    }

    public void RemoveLine(int lineNo)
    {
        if (State != VoucherState.Draft)
            throw new DomainException(ErrorCodes.VoucherStateInvalid,
                "حذف ردیف فقط در سند موقت ممکن است.");
        var line = _lines.FirstOrDefault(l => l.LineNo == lineNo)
            ?? throw new DomainException(ErrorCodes.VoucherHasNoLines, "ردیف یافت نشد.");
        _lines.Remove(line);
        for (var i = 0; i < _lines.Count; i++)
            _lines[i].SetLineNo(i + 1);
        RecalculateTotals();
    }

    public void SetDate(SolarDate date) => VoucherDate = date;

    public void SetDescription(string? description)
    {
        Description = description?.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>ثبت قطعی: تراز + حداقل یک ردیف.</summary>
    public void Post(long actorUserId, DateTimeOffset? at = null)
    {
        if (State != VoucherState.Draft)
            throw new DomainException(ErrorCodes.VoucherStateInvalid,
                "فقط سند موقت قابل قطعی شدن است.");
        if (_lines.Count == 0)
            throw new DomainException(ErrorCodes.VoucherHasNoLines,
                "سند باید حداقل یک ردیف داشته باشد.");
        if (VoucherNo <= 0)
            throw new DomainException(ErrorCodes.VoucherNumberTaken,
                "شماره سند هنوز تعیین نشده است.");
        EnsureBalanced();

        State = VoucherState.Posted;
        PostedBy = actorUserId;
        PostedAt = at ?? DateTimeOffset.UtcNow;
        UpdatedAt = PostedAt.Value;
    }

    /// <summary>بازگشت قطعی → موقت؛ فقط با مجوز (در Application چک می‌شود) + لاگ.</summary>
    public void Unpost(long actorUserId)
    {
        if (State == VoucherState.Draft)
            return;
        if (State == VoucherState.Reconciled)
            throw new DomainException(ErrorCodes.VoucherStateInvalid,
                "ابتدا انطباق را لغو کنید.");
        State = VoucherState.Draft;
        PostedBy = null;
        PostedAt = null;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void MarkReconciled()
    {
        if (State != VoucherState.Posted)
            throw new DomainException(ErrorCodes.VoucherMustBePostedToReconcile,
                "فقط سند قطعی قابل انطباق است.");
        State = VoucherState.Reconciled;
    }

    public void MarkPostedFromReconcile() => State = VoucherState.Posted;

    public void Delete()
    {
        if (State != VoucherState.Draft)
            throw new DomainException(ErrorCodes.VoucherOnlyDraftDeletable,
                "فقط سند موقت قابل حذف است.");
        DeletedAt = DateTimeOffset.UtcNow;
    }

    public bool IsPosted => State is VoucherState.Posted or VoucherState.Reconciled;

    /// <summary>جمع بدهکار باید برابر جمع بستانکار باشد.</summary>
    public void EnsureBalanced()
    {
        if (_lines.Count == 0)
            throw new DomainException(ErrorCodes.VoucherHasNoLines,
                "سند باید حداقل یک ردیف داشته باشد.");
        if (TotalDebit != TotalCredit)
        {
            var diff = TotalDebit.Value - TotalCredit.Value;
            var message = diff > 0
                ? $"جمع بدهکار و بستانکار سند برابر نیست. تفاوت: {Math.Abs(diff):N0} ریال (بیشتر بدهکار)."
                : $"جمع بدهکار و بستانکار سند برابر نیست. تفاوت: {Math.Abs(diff):N0} ریال (بیشتر بستانکار).";
            throw new DomainException(ErrorCodes.VoucherNotBalanced, message);
        }
    }

    private void RecalculateTotals()
    {
        TotalDebit = _lines.Aggregate(Money.Zero, (s, l) => s + l.Debit);
        TotalCredit = _lines.Aggregate(Money.Zero, (s, l) => s + l.Credit);
    }
}

public class VoucherLine : Entity
{
    public long VoucherId { get; private set; }
    public int LineNo { get; private set; }
    public long AccountId { get; private set; }
    public long? PartyId { get; private set; }
    public Money Debit { get; private set; } = Money.Zero;
    public Money Credit { get; private set; } = Money.Zero;
    public string? Description { get; private set; }

    private VoucherLine() { }

    internal static VoucherLine Create(
        long voucherId,
        int lineNo,
        long accountId,
        Money debit,
        Money credit,
        long? partyId,
        string? description)
    {
        return new VoucherLine
        {
            VoucherId = voucherId,
            LineNo = lineNo,
            AccountId = accountId,
            Debit = debit,
            Credit = credit,
            PartyId = partyId,
            Description = description?.Trim()
        };
    }

    internal void SetLineNo(int no) => LineNo = no;
}
