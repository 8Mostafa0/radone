using RadOne.Domain.Entities;
using RadOne.Domain.Enums;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;
using RadOne.Domain.Services;

namespace RadOne.Domain.Tests;

public class VoucherTests
{
    private static Voucher NewDraft(long companyId = 1, long fyId = 10) =>
        Voucher.CreateDraft(companyId, fyId, new SolarDate(1405, 5, 15), createdBy: 1);

    [Fact]
    public void Draft_WithBalancedLines_CanPost()
    {
        var v = NewDraft();
        v.AddLine(accountId: 100, new Money(1_000_000), Money.Zero);
        v.AddLine(accountId: 200, Money.Zero, new Money(1_000_000));
        v.AssignNumber(1, "000001");

        v.Post(actorUserId: 1);

        Assert.Equal(VoucherState.Posted, v.State);
        Assert.Equal(v.TotalDebit, v.TotalCredit);
    }

    [Fact]
    public void UnbalancedVoucher_CannotPost()
    {
        var v = NewDraft();
        v.AddLine(100, new Money(1_000_000), Money.Zero);
        v.AddLine(200, Money.Zero, new Money(500_000));
        v.AssignNumber(1, "000001");

        var ex = Assert.Throws<DomainException>(() => v.Post(1));
        Assert.Equal(ErrorCodes.VoucherNotBalanced, ex.Code);
        Assert.Contains("500,000", ex.Message);
    }

    [Fact]
    public void Line_WithBothSides_Rejected()
    {
        var v = NewDraft();
        var ex = Assert.Throws<DomainException>(() =>
            v.AddLine(100, new Money(100), new Money(100)));
        Assert.Equal(ErrorCodes.VoucherLineBothSides, ex.Code);
    }

    [Fact]
    public void Line_WithNoSide_Rejected()
    {
        var v = NewDraft();
        var ex = Assert.Throws<DomainException>(() =>
            v.AddLine(100, Money.Zero, Money.Zero));
        Assert.Equal(ErrorCodes.VoucherLineNoSide, ex.Code);
    }

    [Fact]
    public void NegativeAmount_Rejected()
    {
        var v = NewDraft();
        var ex = Assert.Throws<DomainException>(() =>
            v.AddLine(100, new Money(-100), Money.Zero));
        Assert.Equal(ErrorCodes.VoucherLineNegative, ex.Code);
    }

    [Fact]
    public void EmptyVoucher_CannotPost()
    {
        var v = NewDraft();
        v.AssignNumber(1, "1");
        var ex = Assert.Throws<DomainException>(() => v.Post(1));
        Assert.Equal(ErrorCodes.VoucherHasNoLines, ex.Code);
    }

    [Fact]
    public void PostedVoucher_CannotEditLines()
    {
        var v = NewDraft();
        v.AddLine(100, new Money(100), Money.Zero);
        v.AddLine(200, Money.Zero, new Money(100));
        v.AssignNumber(1, "1");
        v.Post(1);

        Assert.Throws<DomainException>(() => v.AddLine(100, new Money(50), Money.Zero));
    }

    [Fact]
    public void OnlyDraft_CanDelete()
    {
        var draft = NewDraft();
        draft.Delete();
        Assert.NotNull(draft.DeletedAt);

        var posted = NewDraft();
        posted.AddLine(100, new Money(10), Money.Zero);
        posted.AddLine(200, Money.Zero, new Money(10));
        posted.AssignNumber(2, "2");
        posted.Post(1);

        var ex = Assert.Throws<DomainException>(() => posted.Delete());
        Assert.Equal(ErrorCodes.VoucherOnlyDraftDeletable, ex.Code);
    }

    [Fact]
    public void Correction_RequiresReference()
    {
        var ex = Assert.Throws<DomainException>(() =>
            Voucher.CreateDraft(1, 10, new SolarDate(1405, 1, 1), 1,
                kind: VoucherKind.Correction));
        Assert.Equal(ErrorCodes.VoucherCorrectionNeedsReference, ex.Code);
    }

    [Fact]
    public void Unpost_ReturnsToDraft()
    {
        var v = NewDraft();
        v.AddLine(100, new Money(100), Money.Zero);
        v.AddLine(200, Money.Zero, new Money(100));
        v.AssignNumber(1, "1");
        v.Post(1);
        v.Unpost(1);

        Assert.Equal(VoucherState.Draft, v.State);
        Assert.Null(v.PostedAt);
    }

    [Fact]
    public void Reconcile_OnlyFromPosted()
    {
        var v = NewDraft();
        var ex = Assert.Throws<DomainException>(() => v.MarkReconciled());
        Assert.Equal(ErrorCodes.VoucherMustBePostedToReconcile, ex.Code);

        v.AddLine(100, new Money(100), Money.Zero);
        v.AddLine(200, Money.Zero, new Money(100));
        v.AssignNumber(1, "1");
        v.Post(1);
        v.MarkReconciled();
        Assert.Equal(VoucherState.Reconciled, v.State);
    }

    [Fact]
    public void RemoveLine_RecalculatesTotals()
    {
        var v = NewDraft();
        v.AddLine(100, new Money(300), Money.Zero);
        v.AddLine(200, Money.Zero, new Money(200));
        v.AddLine(300, Money.Zero, new Money(100));

        v.RemoveLine(2); // حذف ۲۰۰ بستانکار

        Assert.Equal(2, v.Lines.Count);
        Assert.Equal(new Money(300), v.TotalDebit);
        Assert.Equal(new Money(100), v.TotalCredit);
        Assert.Equal(2, v.Lines.First(l => l.AccountId == 300).LineNo);
    }
}
