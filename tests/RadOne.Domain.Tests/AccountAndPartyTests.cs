using RadOne.Domain.Entities;
using RadOne.Domain.Enums;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Domain.Tests;

public class AccountAndPartyTests
{
    [Fact]
    public void Account_RequiresCodeAndName()
    {
        var ex1 = Assert.Throws<DomainException>(() =>
            Account.Create(1, "", "نام", AccountType.Asset, AccountNature.Debit));
        Assert.Equal(ErrorCodes.AccountCodeRequired, ex1.Code);

        var ex2 = Assert.Throws<DomainException>(() =>
            Account.Create(1, "1000", "  ", AccountType.Asset, AccountNature.Debit));
        Assert.Equal(ErrorCodes.AccountNameRequired, ex2.Code);
    }

    [Fact]
    public void Account_WithVouchers_CannotDeactivate()
    {
        var acc = Account.Create(1, "1000", "صندوق", AccountType.Asset, AccountNature.Debit);
        var ex = Assert.Throws<DomainException>(() => acc.Deactivate(hasVouchers: true));
        Assert.Equal(ErrorCodes.AccountHasVouchers, ex.Code);

        acc.Deactivate(hasVouchers: false);
        Assert.False(acc.IsActive);
    }

    [Fact]
    public void Account_Classification()
    {
        var asset = Account.Create(1, "1000", "دارایی", AccountType.Asset, AccountNature.Debit);
        var revenue = Account.Create(1, "4000", "درآمد", AccountType.Revenue, AccountNature.Credit);
        var expense = Account.Create(1, "5000", "هزینه", AccountType.Expense, AccountNature.Debit);

        Assert.True(asset.IsPermanent);
        Assert.False(asset.IsProfitAndLoss);
        Assert.True(revenue.IsProfitAndLoss);
        Assert.True(expense.IsProfitAndLoss);
        Assert.False(expense.IsPermanent);
    }

    [Fact]
    public void Party_RequiresName()
    {
        var ex = Assert.Throws<DomainException>(() => Party.Create(1, "  "));
        Assert.Equal(ErrorCodes.PartyNameRequired, ex.Code);
    }

    [Fact]
    public void Party_SoftDelete()
    {
        var p = Party.Create(1, "مشتری تست", PartyType.Customer);
        p.SoftDelete();
        Assert.False(p.IsActive);
        Assert.NotNull(p.DeletedAt);
    }

    [Fact]
    public void Company_RequiresCodeAndName()
    {
        Assert.Throws<DomainException>(() => Company.Create("", "نام"));
        Assert.Throws<DomainException>(() => Company.Create("c1", " "));
    }

    [Fact]
    public void Company_UpdateAndDeactivate()
    {
        var c = Company.Create("c1", "شرکت قدیم");
        c.Update("شرکت جدید", "legal", "eco", "addr", "021");
        Assert.Equal("شرکت جدید", c.Name);

        c.Deactivate();
        Assert.False(c.IsActive);
    }

    [Fact]
    public void VoucherLink_DifferentCompanies_Rejected()
    {
        var a = Voucher.CreateDraft(1, 1, new SolarDate(1405, 1, 1), 1);
        var b = Voucher.CreateDraft(2, 2, new SolarDate(1405, 1, 1), 1);
        // Post نمی‌کنیم — اول خطای شرکت باید بیاید
        var ex = Assert.Throws<DomainException>(() =>
            VoucherLink.Create(1, a, b, createdBy: 1));
        Assert.Equal(ErrorCodes.NotAuthorized, ex.Code);
    }

    [Fact]
    public void VoucherLink_SameVoucher_Rejected()
    {
        var a = Voucher.CreateDraft(1, 1, new SolarDate(1405, 1, 1), 1);
        a.AddLine(1, new Money(10), Money.Zero);
        a.AddLine(2, Money.Zero, new Money(10));
        a.AssignNumber(1, "1");
        a.Post(1);

        var ex = Assert.Throws<DomainException>(() =>
            VoucherLink.Create(1, a, a, createdBy: 1));
        Assert.Equal(ErrorCodes.InvalidTransition, ex.Code);
    }

    [Fact]
    public void VoucherLink_RequiresPostedSource()
    {
        var source = Voucher.CreateDraft(1, 1, new SolarDate(1405, 1, 1), 1);
        var target = Voucher.CreateDraft(1, 1, new SolarDate(1405, 1, 2), 1);
        target.AddLine(1, new Money(10), Money.Zero);
        target.AddLine(2, Money.Zero, new Money(10));
        target.AssignNumber(1, "1");
        target.Post(1);

        var ex = Assert.Throws<DomainException>(() =>
            VoucherLink.Create(1, source, target, createdBy: 1));
        Assert.Equal(ErrorCodes.VoucherMustBePostedToReconcile, ex.Code);
    }

    [Fact]
    public void AuditLog_RequiresEventCode()
    {
        var ex = Assert.Throws<DomainException>(() =>
            AuditLog.Record("", "Voucher", 1, 1, "admin", 1));
        Assert.Equal(ErrorCodes.NotAuthorized, ex.Code);
    }

    [Fact]
    public void AuditLog_RecordsFields()
    {
        var log = AuditLog.Record("VOUCHER_POST", "Voucher", 5, 1, "admin", 1,
            beforeJson: "{\"state\":\"Draft\"}",
            afterJson: "{\"state\":\"Posted\"}");

        Assert.Equal("VOUCHER_POST", log.EventCode);
        Assert.Equal("Voucher", log.EntityType);
        Assert.Equal(5, log.EntityId);
        Assert.Contains("Posted", log.AfterJson);
    }
}
