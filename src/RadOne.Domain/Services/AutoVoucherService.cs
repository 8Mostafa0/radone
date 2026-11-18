using RadOne.Domain.Entities;
using RadOne.Domain.Enums;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Domain.Services;

/// <summary>پیش‌نمایش و ساخت سند اختتامیه/افتتاحیه (منطق خالص Domain).</summary>
public static class AutoVoucherService
{
    /// <summary>
    /// ردیف‌های اختتامیه: بستن مانده حساب‌های درآمد/هزینه به «سود/زیان سال جاری».
    /// مثبت = مانده بدهکار (بستانکاری بسته می‌شود)؛ منفی = مانده بستانکار.
    /// </summary>
    public static IReadOnlyList<ClosingPreviewLine> BuildClosingPreview(
        IReadOnlyCollection<Account> accounts,
        IReadOnlyCollection<(long AccountId, Money Balance)> balances)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(balances);

        var plAccounts = accounts.Where(a => a.IsProfitAndLoss && a.IsActive).ToDictionary(a => a.Id);
        var lines = new List<ClosingPreviewLine>();

        foreach (var (accountId, balance) in balances)
        {
            if (balance.IsZero)
                continue;
            if (!plAccounts.TryGetValue(accountId, out var account))
                continue;

            // مانده بدهکار (دارایی‌گونه درآمد/هزینه؟) → بستن با بستانکار همان مبلغ
            if (balance.Value > 0)
            {
                // مانده بدهکار → Credit برای بستن
                lines.Add(new ClosingPreviewLine(
                    account.Id, account.Code, account.Name,
                    Debit: Money.Zero, Credit: balance));
            }
            else
            {
                var abs = new Money(Math.Abs(balance.Value));
                lines.Add(new ClosingPreviewLine(
                    account.Id, account.Code, account.Name,
                    Debit: abs, Credit: Money.Zero));
            }
        }

        if (lines.Count == 0)
            return Array.Empty<ClosingPreviewLine>();

        // سمت مقابل: جمع کل به حساب سود/زیان
        var totalDebit = lines.Aggregate(Money.Zero, (s, l) => s + l.Debit);
        var totalCredit = lines.Aggregate(Money.Zero, (s, l) => s + l.Credit);

        const long ProfitLossAccountId = -1; // نشانگر — در Application به حساب واقعی نگاشت می‌شود
        if (totalDebit > totalCredit)
        {
            var diff = totalDebit - totalCredit;
            lines.Add(new ClosingPreviewLine(
                ProfitLossAccountId, "SORUZI", "سود/زیان سال جاری",
                Debit: Money.Zero, Credit: diff));
        }
        else if (totalCredit > totalDebit)
        {
            var diff = totalCredit - totalDebit;
            lines.Add(new ClosingPreviewLine(
                ProfitLossAccountId, "SORUZI", "سود/زیان سال جاری",
                Debit: diff, Credit: Money.Zero));
        }

        // تراز نهایی
        var d = lines.Aggregate(Money.Zero, (s, l) => s + l.Debit);
        var c = lines.Aggregate(Money.Zero, (s, l) => s + l.Credit);
        if (d != c)
            throw new DomainException(ErrorCodes.VoucherNotBalanced,
                "پیش‌نمایش اختتامیه متوازن نیست — با پشتیبانی تماس بگیرید.");

        return lines;
    }

    /// <summary>
    /// ردیف‌های افتتاحیه: انتقال مانده حساب‌های دائمی (دارایی/بدهی/حقوق صاحبان).
    /// </summary>
    public static IReadOnlyList<OpeningPreviewLine> BuildOpeningPreview(
        IReadOnlyCollection<Account> accounts,
        IReadOnlyCollection<(long AccountId, Money Balance)> balances)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(balances);

        var permanent = accounts.Where(a => a.IsPermanent && a.IsActive).ToDictionary(a => a.Id);
        var lines = new List<OpeningPreviewLine>();

        foreach (var (accountId, balance) in balances)
        {
            if (balance.IsZero)
                continue;
            if (!permanent.TryGetValue(accountId, out var account))
                continue;

            lines.Add(new OpeningPreviewLine(
                account.Id, account.Code, account.Name,
                OpeningBalance: balance));
        }

        return lines;
    }

    /// <summary>آیا این شرکت/سال قبلاً سند اختتامیه ثبت کرده؟</summary>
    public static bool HasClosingVoucher(IEnumerable<Voucher> vouchers, long fiscalYearId) =>
        vouchers.Any(v =>
            v.FiscalYearId == fiscalYearId &&
            v.Kind == VoucherKind.Closing &&
            v.DeletedAt is null);

    public static bool HasOpeningVoucher(IEnumerable<Voucher> vouchers, long fiscalYearId) =>
        vouchers.Any(v =>
            v.FiscalYearId == fiscalYearId &&
            v.Kind == VoucherKind.Opening &&
            v.DeletedAt is null);
}

/// <summary>یک ردیف پیش‌نمایش اختتامیه — فقط برای نمایش/تأیید.</summary>
public sealed record ClosingPreviewLine(
    long AccountId,
    string AccountCode,
    string AccountName,
    Money Debit,
    Money Credit);

/// <summary>یک ردیف پیش‌نمایش افتتاحیه.</summary>
public sealed record OpeningPreviewLine(
    long AccountId,
    string AccountCode,
    string AccountName,
    Money OpeningBalance);
