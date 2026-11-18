using RadOne.Domain.Entities;
using RadOne.Domain.Enums;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;
using RadOne.Domain.Services;

namespace RadOne.Domain.Tests;

public class FiscalYearTests
{
    private static FiscalYear NewFy(long companyId = 1, string label = "1405") =>
        FiscalYear.Create(companyId, label, new SolarDate(1405, 1, 1), new SolarDate(1405, 12, 29));

    [Fact]
    public void Create_InvalidRange_Throws()
    {
        var ex = Assert.Throws<DomainException>(() =>
            FiscalYear.Create(1, "1405", new SolarDate(1405, 12, 1), new SolarDate(1405, 1, 1)));
        Assert.Equal(ErrorCodes.FiscalYearRangeInvalid, ex.Code);
    }

    [Fact]
    public void Activate_FromFuture_Succeeds()
    {
        var fy = NewFy();
        fy.Activate(actorUserId: 1, anotherActiveExists: false);
        Assert.Equal(FiscalYearStatus.Active, fy.Status);
        Assert.True(fy.AllowsVoucherEntry);
    }

    [Fact]
    public void Activate_WhenAnotherActive_Throws()
    {
        var fy = NewFy();
        var ex = Assert.Throws<DomainException>(() =>
            fy.Activate(actorUserId: 1, anotherActiveExists: true));
        Assert.Equal(ErrorCodes.AnotherYearIsActive, ex.Code);
    }

    [Fact]
    public void CloseActive_Succeeds_AndBlocksEntry()
    {
        var fy = NewFy();
        fy.Activate(1, false);
        fy.Close(1);

        Assert.Equal(FiscalYearStatus.Closed, fy.Status);
        Assert.False(fy.AllowsVoucherEntry);
        Assert.Contains(fy.History(), e => e.ToStatus == FiscalYearStatus.Closed);
    }

    [Fact]
    public void Close_FromFuture_Throws()
    {
        var fy = NewFy();
        var ex = Assert.Throws<DomainException>(() => fy.Close(1));
        Assert.Equal(ErrorCodes.CannotCloseInactiveYear, ex.Code);
    }

    [Fact]
    public void FullReopenWorkflow_5Steps()
    {
        var oldYear = NewFy(1, "1404");
        oldYear.Activate(1, false);
        oldYear.Close(1, "پایان سال");

        var newYear = NewFy(1, "1405");
        newYear.Activate(1, false);

        // گام ۱+۲
        var session = FiscalYearWorkflow.BeginReopen(
            currentActive: newYear,
            targetToReopen: oldYear,
            actorUserId: 1,
            reason: "اصلاح مانده");

        Assert.Equal(FiscalYearStatus.TemporarilyClosed, newYear.Status);
        Assert.Equal(FiscalYearStatus.Reopened, oldYear.Status);
        Assert.False(newYear.AllowsVoucherEntry);
        Assert.True(oldYear.AllowsVoucherEntry); // Reopened هم اجازه ثبت دارد (برای اصلاح)

        // گام ۳ (کار کاربر) سپس ۴+۵
        FiscalYearWorkflow.EndReopen(newYear, oldYear, actorUserId: 1);

        Assert.Equal(FiscalYearStatus.Closed, oldYear.Status);
        Assert.Equal(FiscalYearStatus.Active, newYear.Status);
        Assert.True(newYear.AllowsVoucherEntry);
        Assert.False(oldYear.AllowsVoucherEntry);

        // تاریخچه کامل ثبت شده
        Assert.True(oldYear.History().Count >= 3);
        Assert.True(newYear.History().Count >= 3);
    }

    [Fact]
    public void TemporarilyClose_OnlyFromActive()
    {
        var fy = NewFy();
        var ex = Assert.Throws<DomainException>(() => fy.TemporarilyClose(1));
        Assert.Equal(ErrorCodes.CannotCloseInactiveYear, ex.Code);
    }

    [Fact]
    public void Reopen_RequiresReason()
    {
        var fy = NewFy();
        fy.Activate(1, false);
        fy.Close(1);

        var ex = Assert.Throws<DomainException>(() => fy.Reopen(1, reason: "  "));
        Assert.Equal(ErrorCodes.NotAuthorized, ex.Code);
    }

    [Fact]
    public void Reopen_OnlyFromClosed()
    {
        var fy = NewFy();
        fy.Activate(1, false);
        var ex = Assert.Throws<DomainException>(() => fy.Reopen(1, "دلیل"));
        Assert.Equal(ErrorCodes.CannotReopenFromStatus, ex.Code);
    }

    [Fact]
    public void Contains_DateInRange()
    {
        var fy = NewFy();
        Assert.True(fy.Contains(new SolarDate(1405, 1, 1)));
        Assert.True(fy.Contains(new SolarDate(1405, 12, 29)));
        Assert.False(fy.Contains(new SolarDate(1404, 12, 29)));
        Assert.False(fy.Contains(new SolarDate(1406, 1, 1)));
    }

    [Fact]
    public void BeginReopen_DifferentCompanies_Throws()
    {
        var current = NewFy(companyId: 1, label: "1405");
        current.Activate(1, false);

        var other = NewFy(companyId: 2, label: "1404");
        other.Activate(2, false);
        other.Close(2);

        var ex = Assert.Throws<DomainException>(() =>
            FiscalYearWorkflow.BeginReopen(current, other, 1, "x"));
        Assert.Equal(ErrorCodes.NotAuthorized, ex.Code);
    }
}
