using RadOne.Domain.Entities;
using RadOne.Domain.Enums;

namespace RadOne.Domain.Services;

/// <summary>
/// محاسبه شماره بعدی سند — مقاوم در برابر ری‌استارت
/// (از Max شماره‌های موجود، نه شمارنده حافظه‌ای).
/// </summary>
public static class NumberingService
{
    /// <summary>
    /// شماره بعدی را از حداکثر شماره‌های صادرشده محاسبه می‌کند.
    /// PerYearFrom1 / YearPrefix: محدود به سال مالی.
    /// Continuous: کل شرکت.
    /// </summary>
    public static long NextNumber(
        NumberingRule rule,
        IEnumerable<Voucher> existingVouchers,
        long? fiscalYearId)
    {
        ArgumentNullException.ThrowIfNull(rule);

        IEnumerable<Voucher> scope = existingVouchers.Where(v => v.CompanyId == rule.CompanyId);

        if (rule.Mode != NumberingMode.Continuous && fiscalYearId is long fyId)
            scope = scope.Where(v => v.FiscalYearId == fyId);

        var max = scope.Select(v => v.VoucherNo).DefaultIfEmpty(0).Max();
        return max + 1;
    }

    public static (long Number, string Text) Next(
        NumberingRule rule,
        IEnumerable<Voucher> existingVouchers,
        long fiscalYearId,
        int displayYear)
    {
        var n = NextNumber(rule, existingVouchers, fiscalYearId);
        var text = rule.Format(n, displayYear);
        return (n, text);
    }

    /// <summary>قفل الگو: پس از وجود حداقل یک سند در شرکت.</summary>
    public static bool IsLocked(IEnumerable<Voucher> companyVouchers) =>
        companyVouchers.Any(v => v.DeletedAt is null);
}
