using RadOne.Domain.Enums;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Domain.Entities;

public class NumberingRule : Entity
{
    public long CompanyId { get; private set; }
    public NumberingMode Mode { get; private set; }
    public string? PrefixFormat { get; private set; }
    public int Padding { get; private set; } = 6;
    public bool IsActive { get; private set; } = true;
    public SolarDate EffectiveFrom { get; private set; }
    public string? ChangeReason { get; private set; }
    public long CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;

    private NumberingRule() { }

    public static NumberingRule Create(
        long companyId,
        NumberingMode mode,
        SolarDate effectiveFrom,
        long createdBy,
        int padding = 6,
        string? prefixFormat = null,
        string? changeReason = null)
    {
        if (companyId <= 0)
            throw new DomainException(ErrorCodes.CompanyNameRequired, "شرکت نامعتبر است.");
        if (padding is < 1 or > 12)
            throw new DomainException(ErrorCodes.NumberingPaddingInvalid,
                "طول شماره باید بین ۱ تا ۱۲ باشد.");
        if (mode == NumberingMode.YearPrefix && string.IsNullOrWhiteSpace(prefixFormat))
            prefixFormat = "{year}-";

        return new NumberingRule
        {
            CompanyId = companyId,
            Mode = mode,
            PrefixFormat = prefixFormat,
            Padding = padding,
            EffectiveFrom = effectiveFrom,
            CreatedBy = createdBy,
            ChangeReason = changeReason
        };
    }

    /// <summary>
    /// تغییر الگو: پس از قفل (وجود سند) نیاز به دلیل و مجوز مدیر دارد.
    /// شماره‌های قبلی هرگز تغییر نمی‌کنند — فقط قانون جدید INSERT می‌شود.
    /// </summary>
    public static NumberingRule Change(
        NumberingRule current,
        NumberingMode newMode,
        SolarDate effectiveFrom,
        long newCreatedBy,
        bool isLocked,
        bool actorIsManager,
        string? reason,
        int padding = 6,
        string? prefixFormat = null)
    {
        if (isLocked)
        {
            if (!actorIsManager)
                throw new DomainException(ErrorCodes.NumberingChangeRequiresManager,
                    "پس از ثبت اولین سند، تغییر الگو فقط با مدیر مجاز است.");
            if (string.IsNullOrWhiteSpace(reason))
                throw new DomainException(ErrorCodes.NumberingChangeRequiresReason,
                    "برای تغییر الگو پس از قفل، دلیل الزامی است.");
        }

        return Create(current.CompanyId, newMode, effectiveFrom, newCreatedBy, padding, prefixFormat, reason);
    }

    /// <summary>غیرفعال‌سازی قانون قبلی هنگام تغییر الگو.</summary>
    public void DeactivateForChange() => IsActive = false;

    /// <summary>قالب نمایشی شماره — برای YearPrefix مانند 1405-000001.</summary>
    public string Format(long number, int? year = null)
    {
        var n = number.ToString().PadLeft(Padding, '0');
        return Mode switch
        {
            NumberingMode.YearPrefix => $"{year ?? EffectiveFrom.Year}-{n}",
            _ => n
        };
    }
}
