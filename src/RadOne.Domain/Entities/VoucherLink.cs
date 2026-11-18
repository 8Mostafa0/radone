using RadOne.Domain.Enums;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Domain.Entities;

public class VoucherLink : Entity
{
    public long CompanyId { get; private set; }
    public long SourceVoucherId { get; private set; }
    public long TargetVoucherId { get; private set; }
    public VoucherLinkType LinkType { get; private set; } = VoucherLinkType.Match;
    public string? Note { get; private set; }
    public long CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;

    private VoucherLink() { }

    public static VoucherLink Create(
        long companyId,
        Voucher source,
        Voucher target,
        long createdBy,
        VoucherLinkType type = VoucherLinkType.Match,
        string? note = null)
    {
        if (source.CompanyId != companyId || target.CompanyId != companyId)
            throw new DomainException(ErrorCodes.NotAuthorized, "انطباق فقط داخل یک شرکت مجاز است.");
        if (ReferenceEquals(source, target) || (source.Id > 0 && source.Id == target.Id))
            throw new DomainException(ErrorCodes.InvalidTransition, "سند نمی‌تواند با خودش انطباق یابد.");
        if (!target.IsPosted)
            throw new DomainException(ErrorCodes.VoucherMustBePostedToReconcile,
                "سند مقصد باید قطعی یا منطبق باشد.");
        if (!source.IsPosted)
            throw new DomainException(ErrorCodes.VoucherMustBePostedToReconcile,
                "سند مبدأ باید قطعی باشد.");

        return new VoucherLink
        {
            CompanyId = companyId,
            SourceVoucherId = source.Id,
            TargetVoucherId = target.Id,
            LinkType = type,
            Note = note?.Trim(),
            CreatedBy = createdBy
        };
    }
}
