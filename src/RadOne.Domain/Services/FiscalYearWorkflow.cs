using RadOne.Domain.Entities;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Domain.Services;

/// <summary>
/// گردش سال مالی: بستن → (در صورت نیاز) بازگشایی → فعال‌سازی.
/// تمام گذارها روی موجودیت ثبت می‌شوند؛ Application آن‌ها را ذخیره و لاگ می‌کند.
/// </summary>
public static class FiscalYearWorkflow
{
    /// <summary>
    /// بستن سال Active فعلی (گام صفر بازگشایی یا بستن عادی).
    /// </summary>
    public static void CloseActive(FiscalYear active, long actorUserId, string? reason = null)
    {
        ArgumentNullException.ThrowIfNull(active);
        active.Close(actorUserId, reason);
    }

    /// <summary>
    /// بازگشایی کامل (۵ گام) — فرض: سال هدف Closed و سال فعال فعلی Active.
    /// خروجی: سال هدف → Reopened؛ سال قبلی → در انتظار Reactivate پس از کار کاربر.
    /// </summary>
    public static ReopenSession BeginReopen(
        FiscalYear currentActive,
        FiscalYear targetToReopen,
        long actorUserId,
        string reason)
    {
        ArgumentNullException.ThrowIfNull(currentActive);
        ArgumentNullException.ThrowIfNull(targetToReopen);

        if (ReferenceEquals(currentActive, targetToReopen) ||
            (currentActive.Id > 0 && currentActive.Id == targetToReopen.Id))
            throw new DomainException(ErrorCodes.InvalidTransition,
                "سال فعال فعلی را نمی‌توان مستقیماً بازگشایی کرد؛ ابتدا ببندید.");
        if (currentActive.Status != Enums.FiscalYearStatus.Active)
            throw new DomainException(ErrorCodes.NoActiveFiscalYear,
                "سال فعال فعلی یافت نشد.");
        if (targetToReopen.CompanyId != currentActive.CompanyId)
            throw new DomainException(ErrorCodes.NotAuthorized,
                "بازگشایی فقط داخل یک شرکت مجاز است.");

        // گام ۱: بستن موقت سال فعال
        currentActive.TemporarilyClose(actorUserId, "بازگشایی سال قبلی");

        // گام ۲: بازگشایی سال قدیمی
        targetToReopen.Reopen(actorUserId, reason);

        return new ReopenSession(currentActive.Id, targetToReopen.Id, actorUserId);
    }

    /// <summary>
    /// پایان بازگشایی: سال هدف دوباره بسته + سال موقتاً بسته دوباره فعال.
    /// </summary>
    public static void EndReopen(
        FiscalYear previouslyActive,
        FiscalYear reopened,
        long actorUserId)
    {
        ArgumentNullException.ThrowIfNull(previouslyActive);
        ArgumentNullException.ThrowIfNull(reopened);

        // گام ۴: سال بازشده → Closed
        reopened.Close(actorUserId, "پایان اصلاحات بازگشایی");

        // گام ۵: سال موقتاً بسته → Active
        previouslyActive.ReactivateFromTempClose(actorUserId);
    }
}

/// <summary>نشانگر یک نشست بازگشایی (در Application نگهداری می‌شود).</summary>
public sealed record ReopenSession(long TempClosedFiscalYearId, long ReopenedFiscalYearId, long ActorUserId);
