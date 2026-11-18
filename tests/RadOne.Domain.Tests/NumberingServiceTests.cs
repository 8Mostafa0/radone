using RadOne.Domain.Entities;
using RadOne.Domain.Enums;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;
using RadOne.Domain.Services;

namespace RadOne.Domain.Tests;

public class NumberingServiceTests
{
    private static NumberingRule Rule(NumberingMode mode, int padding = 6, string? prefix = null) =>
        NumberingRule.Create(1, mode, new SolarDate(1405, 1, 1), createdBy: 1, padding, prefix);

    private static Voucher V(long no, long fyId, long companyId = 1)
    {
        var v = Voucher.CreateDraft(companyId, fyId, new SolarDate(1405, 1, 1), 1);
        v.AssignNumber(no, no.ToString());
        return v;
    }

    [Fact]
    public void PerYearFrom1_StartsAtOne()
    {
        var rule = Rule(NumberingMode.PerYearFrom1);
        var next = NumberingService.NextNumber(rule, Array.Empty<Voucher>(), fiscalYearId: 10);
        Assert.Equal(1, next);
    }

    [Fact]
    public void PerYearFrom1_MaxInSameYear()
    {
        var rule = Rule(NumberingMode.PerYearFrom1);
        var existing = new[] { V(1, 10), V(5, 10), V(3, 99) }; // سال ۹۹ نادیده گرفته می‌شود
        var next = NumberingService.NextNumber(rule, existing, fiscalYearId: 10);
        Assert.Equal(6, next);
    }

    [Fact]
    public void Continuous_AcrossYears()
    {
        var rule = Rule(NumberingMode.Continuous);
        var existing = new[] { V(1, 10), V(7, 99) };
        var next = NumberingService.NextNumber(rule, existing, fiscalYearId: 10);
        Assert.Equal(8, next);
    }

    [Fact]
    public void YearPrefix_FormatsDisplay()
    {
        var rule = Rule(NumberingMode.YearPrefix, padding: 6, prefix: "{year}-");
        var text = rule.Format(42, year: 1405);
        Assert.Equal("1405-000042", text);
    }

    [Fact]
    public void Next_ReturnsNumberAndText()
    {
        var rule = Rule(NumberingMode.YearPrefix, padding: 6);
        var existing = new[] { V(1, 10), V(2, 10) };
        var (n, text) = NumberingService.Next(rule, existing, fiscalYearId: 10, displayYear: 1405);
        Assert.Equal(3, n);
        Assert.Equal("1405-000003", text);
    }

    [Fact]
    public void IsLocked_AfterFirstVoucher()
    {
        Assert.False(NumberingService.IsLocked(Array.Empty<Voucher>()));
        Assert.True(NumberingService.IsLocked(new[] { V(1, 10) }));
    }

    [Fact]
    public void Change_BeforeLock_NoReasonNeeded()
    {
        var current = Rule(NumberingMode.PerYearFrom1);
        var next = NumberingRule.Change(
            current, NumberingMode.Continuous, new SolarDate(1405, 2, 1),
            newCreatedBy: 1, isLocked: false, actorIsManager: false, reason: null);
        Assert.Equal(NumberingMode.Continuous, next.Mode);
    }

    [Fact]
    public void Change_AfterLock_RequiresManagerAndReason()
    {
        var current = Rule(NumberingMode.PerYearFrom1);

        var ex1 = Assert.Throws<DomainException>(() =>
            NumberingRule.Change(current, NumberingMode.Continuous,
                new SolarDate(1405, 2, 1), 1,
                isLocked: true, actorIsManager: false, reason: "x"));
        Assert.Equal(ErrorCodes.NumberingChangeRequiresManager, ex1.Code);

        var ex2 = Assert.Throws<DomainException>(() =>
            NumberingRule.Change(current, NumberingMode.Continuous,
                new SolarDate(1405, 2, 1), 1,
                isLocked: true, actorIsManager: true, reason: "  "));
        Assert.Equal(ErrorCodes.NumberingChangeRequiresReason, ex2.Code);

        var ok = NumberingRule.Change(current, NumberingMode.Continuous,
            new SolarDate(1405, 2, 1), 1,
            isLocked: true, actorIsManager: true, reason: "نیاز مدیریت");
        Assert.Equal(NumberingMode.Continuous, ok.Mode);
        Assert.Equal("نیاز مدیریت", ok.ChangeReason);
    }

    [Fact]
    public void Padding_Invalid_Throws()
    {
        var ex = Assert.Throws<DomainException>(() =>
            NumberingRule.Create(1, NumberingMode.PerYearFrom1, new SolarDate(1405, 1, 1), 1, padding: 0));
        Assert.Equal(ErrorCodes.NumberingPaddingInvalid, ex.Code);
    }

    [Fact]
    public void SimulatedNetwork_NoDuplicateNumbers()
    {
        // دو «درخواست همزمان» از همان مجموعه موجود محاسبه می‌کنند
        var rule = Rule(NumberingMode.PerYearFrom1);
        var store = new List<Voucher>();

        var (n1, t1) = NumberingService.Next(rule, store, 10, 1405);
        var v1 = Voucher.CreateDraft(1, 10, new SolarDate(1405, 1, 1), 1);
        v1.AssignNumber(n1, t1);
        store.Add(v1);

        var (n2, _) = NumberingService.Next(rule, store, 10, 1405);
        Assert.Equal(2, n2);
        Assert.NotEqual(t1, NumberingService.Next(rule, store, 10, 1405).Text);
    }
}
