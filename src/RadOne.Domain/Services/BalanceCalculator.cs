using RadOne.Domain.Entities;
using RadOne.Domain.Primitives;

namespace RadOne.Domain.Services;

/// <summary>کمکی‌های تراز برای گزارش‌ها و تست.</summary>
public static class BalanceCalculator
{
    /// <summary>مانده هر حساب = بدهکار − بستانکار (اسناد قطعی/منطبق).</summary>
    public static IReadOnlyDictionary<long, Money> AccountBalances(
        IEnumerable<Voucher> vouchers)
    {
        var map = new Dictionary<long, Money>();

        foreach (var v in vouchers)
        {
            if (!v.IsPosted)
                continue;

            foreach (var line in v.Lines)
            {
                map.TryGetValue(line.AccountId, out var current);
                var next = current + line.Debit - line.Credit;
                map[line.AccountId] = next;
            }
        }

        return map;
    }

    /// <summary>جمع کل بدهکار و بستانکار اسناد قطعی — باید برابر باشند.</summary>
    public static (Money Debit, Money Credit) Totals(IEnumerable<Voucher> vouchers)
    {
        var posted = vouchers.Where(v => v.IsPosted);
        var debit = posted.Aggregate(Money.Zero, (s, v) => s + v.TotalDebit);
        var credit = posted.Aggregate(Money.Zero, (s, v) => s + v.TotalCredit);
        return (debit, credit);
    }
}
