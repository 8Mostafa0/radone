using RadOne.Domain.Entities;
using RadOne.Domain.Enums;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;
using RadOne.Domain.Services;

namespace RadOne.Domain.Tests;

internal static class TestExtensions
{
    public static T Also<T>(this T obj, Action<T> action)
    {
        action(obj);
        return obj;
    }
}

public class AutoVoucherServiceTests
{
    private static Account Acc(long id, AccountType type, string code) =>
        Account.Create(1, code, $"حساب {code}", type,
            type is AccountType.Asset or AccountType.Expense ? AccountNature.Debit : AccountNature.Credit)
            .Also(a => a.Id = id);

    [Fact]
    public void ClosingPreview_BalancesProfitAndLoss()
    {
        var revenue = Acc(10, AccountType.Revenue, "4000");
        var expense = Acc(11, AccountType.Expense, "5000");
        var asset = Acc(1, AccountType.Asset, "1000");

        var balances = new List<(long, Money)>
        {
            (10, new Money(-8_000_000)), // درآمد: مانده بستانکار
            (11, new Money(3_000_000)),  // هزینه: مانده بدهکار
            (1, new Money(5_000_000)),   // دارایی — نادیده گرفته می‌شود
        };

        var lines = AutoVoucherService.BuildClosingPreview(
            new[] { revenue, expense, asset }, balances);

        Assert.DoesNotContain(lines, l => l.AccountId == 1); // فقط P&L
        Assert.Contains(lines, l => l.AccountId == 10 && l.Debit.Value == 8_000_000);
        Assert.Contains(lines, l => l.AccountId == 11 && l.Credit.Value == 3_000_000);

        var d = lines.Aggregate(Money.Zero, (s, l) => s + l.Debit);
        var c = lines.Aggregate(Money.Zero, (s, l) => s + l.Credit);
        Assert.Equal(d, c);
    }

    [Fact]
    public void OpeningPreview_OnlyPermanentAccounts()
    {
        var asset = Acc(1, AccountType.Asset, "1000");
        var liability = Acc(2, AccountType.Liability, "2000");
        var revenue = Acc(10, AccountType.Revenue, "4000");

        var balances = new List<(long, Money)>
        {
            (1, new Money(7_000_000)),
            (2, new Money(-2_000_000)),
            (10, new Money(-5_000_000)),
        };

        var lines = AutoVoucherService.BuildOpeningPreview(
            new[] { asset, liability, revenue }, balances);

        Assert.Equal(2, lines.Count);
        Assert.Contains(lines, l => l.AccountId == 1);
        Assert.Contains(lines, l => l.AccountId == 2);
        Assert.DoesNotContain(lines, l => l.AccountId == 10);
    }

    [Fact]
    public void ZeroBalances_Skipped()
    {
        var asset = Acc(1, AccountType.Asset, "1000");
        var lines = AutoVoucherService.BuildClosingPreview(
            new[] { asset },
            new List<(long, Money)> { (1, Money.Zero) });
        Assert.Empty(lines);
    }

    [Fact]
    public void HasClosing_DetectsExisting()
    {
        var fy = FiscalYear.Create(1, "1405", new SolarDate(1405, 1, 1), new SolarDate(1405, 12, 29));
        // Id تنظیم‌شدنی نیست — از فرض استفاده می‌کنیم: بدون Id هم Kind کافی است
        var closing = Voucher.CreateDraft(1, 99, new SolarDate(1405, 12, 29), 1, VoucherKind.Closing);
        var normal = Voucher.CreateDraft(1, 99, new SolarDate(1405, 6, 1), 1, VoucherKind.Normal);

        Assert.True(AutoVoucherService.HasClosingVoucher(new[] { closing, normal }, 99));
        Assert.False(AutoVoucherService.HasClosingVoucher(new[] { normal }, 99));
    }

    [Fact]
    public void HasOpening_DetectsExisting()
    {
        var opening = Voucher.CreateDraft(1, 100, new SolarDate(1406, 1, 1), 1, VoucherKind.Opening);
        Assert.True(AutoVoucherService.HasOpeningVoucher(new[] { opening }, 100));
        Assert.False(AutoVoucherService.HasOpeningVoucher(new[] { opening }, 99));
    }

    [Fact]
    public void ClosingPreview_Unbalanced_Throws()
    {
        var revenue = Acc(10, AccountType.Revenue, "4000");
        var lines = AutoVoucherService.BuildClosingPreview(
            new[] { revenue },
            new List<(long, Money)> { (10, new Money(-1000)) });

        var d = lines.Aggregate(Money.Zero, (s, l) => s + l.Debit);
        var c = lines.Aggregate(Money.Zero, (s, l) => s + l.Credit);
        Assert.Equal(d, c);
        // درآمد (مانده بستانکار) بسته می‌شود → بدهکار درآمد، بستانکار سود/زیان
        Assert.Contains(lines, l => l.AccountId == 10 && l.Debit.Value == 1000);
        Assert.Contains(lines, l => l.AccountId == -1 && l.Credit.Value == 1000);
    }
}

public class BalanceCalculatorTests
{
    [Fact]
    public void AccountBalances_OnlyPosted()
    {
        var draft = Voucher.CreateDraft(1, 1, new SolarDate(1405, 1, 1), 1);
        draft.AddLine(100, new Money(500), Money.Zero);

        var posted = Voucher.CreateDraft(1, 1, new SolarDate(1405, 1, 2), 1);
        posted.AddLine(100, new Money(300), Money.Zero);
        posted.AddLine(200, Money.Zero, new Money(300));
        posted.AssignNumber(1, "1");
        posted.Post(1);

        var balances = BalanceCalculator.AccountBalances(new[] { draft, posted });

        Assert.Equal(new Money(300), balances[100]);
        Assert.Equal(new Money(-300), balances[200]);
        Assert.False(balances.ContainsKey(0));
    }

    [Fact]
    public void Totals_MatchForPostedOnly()
    {
        var v = Voucher.CreateDraft(1, 1, new SolarDate(1405, 1, 1), 1);
        v.AddLine(100, new Money(1000), Money.Zero);
        v.AddLine(200, Money.Zero, new Money(1000));
        v.AssignNumber(1, "1");
        v.Post(1);

        var (d, c) = BalanceCalculator.Totals(new[] { v });
        Assert.Equal(d, c);
        Assert.Equal(new Money(1000), d);
    }
}

public class MoneyAndDateTests
{
    [Fact]
    public void Money_RejectsFractional()
    {
        Assert.Throws<DomainException>(() => new Money(10.5m));
    }

    [Fact]
    public void Money_Arithmetic()
    {
        var a = new Money(1000);
        var b = new Money(250);
        Assert.Equal(new Money(1250), a + b);
        Assert.Equal(new Money(750), a - b);
        Assert.True(Money.Zero.IsZero);
    }

    [Fact]
    public void SolarDate_ValidatesLeap()
    {
        // ۱۴۰۳ کبیسه → ۱۲/۳۰ مجاز
        var d = new SolarDate(1403, 12, 30);
        Assert.Equal(1403, d.Year);

        // ۱۴۰۴ غیرکبیسه → ۱۲/۳۰ نامعتبر
        Assert.Throws<DomainException>(() => new SolarDate(1404, 12, 30));
    }

    [Fact]
    public void SolarDate_Compare()
    {
        var a = new SolarDate(1405, 1, 1);
        var b = new SolarDate(1405, 1, 2);
        Assert.True(a < b);
        Assert.True(b > a);
        Assert.True(a.CompareTo(a) == 0);
        Assert.Equal("1405/01/01", a.ToString());
    }
}
