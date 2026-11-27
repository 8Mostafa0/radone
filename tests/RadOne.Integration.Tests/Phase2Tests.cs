using Microsoft.EntityFrameworkCore;
using RadOne.Application.DTOs;
using RadOne.Domain.Entities;
using RadOne.Domain.Enums;
using RadOne.Domain.Primitives;
using RadOne.Infrastructure.Audit;
using RadOne.Infrastructure.Data;
using RadOne.Infrastructure.Numbering;
using RadOne.Infrastructure.Services;

namespace RadOne.Integration.Tests;

/// <summary>تست‌های فاز ۲: جریان وجوه و نقش‌ها (U28).</summary>
public class Phase2Tests : IAsyncLifetime
{
    private RadOneDbContext _db = null!;

    public async Task InitializeAsync()
    {
        var cs = ConnectionStringProvider.GetTest();
        var options = new DbContextOptionsBuilder<RadOneDbContext>().UseNpgsql(cs).Options;
        _db = new RadOneDbContext(options);
        try { await _db.Database.EnsureCreatedAsync(); }
        catch (DbUpdateException) { }
        catch (Npgsql.PostgresException) { }
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private async Task<(Company Company, FiscalYear Fy)> SetupAsync(string code)
    {
        var company = Company.Create(code, $"شرکت {code}");
        _db.Companies.Add(company);
        await _db.SaveChangesAsync();

        var fy = FiscalYear.Create(company.Id, "1405",
            new SolarDate(1405, 1, 1), new SolarDate(1405, 12, 29));
        _db.FiscalYears.Add(fy);
        await _db.SaveChangesAsync();
        fy.Activate(1, false);
        await _db.SaveChangesAsync();

        _db.NumberingRules.Add(NumberingRule.Create(
            company.Id, NumberingMode.YearPrefix,
            new SolarDate(1405, 1, 1), 1, 6, "{year}-"));
        await _db.SaveChangesAsync();

        return (company, fy);
    }

    [Fact]
    public async Task CashFlow_ComputesInflowOutflow()
    {
        var (company, fy) = await SetupAsync("CF" + Guid.NewGuid().ToString("N")[..6]);
        var cash = Account.Create(company.Id, "1100", "صندوق", AccountType.Asset, AccountNature.Debit);
        var bank = Account.Create(company.Id, "1200", "بانک", AccountType.Asset, AccountNature.Debit);
        var rev = Account.Create(company.Id, "4100", "فروش", AccountType.Revenue, AccountNature.Credit);
        _db.Accounts.AddRange(cash, bank, rev);
        await _db.SaveChangesAsync();

        var audit = new EfAuditWriter(_db);
        var allocator = new VoucherNumberAllocator(_db);
        var vouchers = new VoucherService(_db, audit, allocator);

        // دریافت نقدی: صندوق بدهکار
        await vouchers.CreateAsync(new CreateVoucherRequest(
            company.Id, fy.Id, "1405/06/01", VoucherKind.Normal, "فروش", 1,
            new[]
            {
                new VoucherLineInput(cash.Id, 5_000_000, 0),
                new VoucherLineInput(rev.Id, 0, 5_000_000)
            }));
        // پرداخت نقدی: صندوق بستانکار
        await vouchers.CreateAsync(new CreateVoucherRequest(
            company.Id, fy.Id, "1405/06/02", VoucherKind.Normal, "پرداخت", 1,
            new[]
            {
                new VoucherLineInput(bank.Id, 2_000_000, 0),
                new VoucherLineInput(cash.Id, 0, 2_000_000)
            }));

        foreach (var v in await _db.Vouchers.Where(v => v.CompanyId == company.Id && v.State == VoucherState.Draft).ToListAsync())
            v.Post(1);
        await _db.SaveChangesAsync();

        var report = new ReportService(_db);
        var cf = await report.CashFlowAsync(new ReportFilter(company.Id, fy.Id));

        // صندوق: +5M −2M = +3M؛ بانک: +2M → مجموع ورودی ≥5M، خروجی 0
        Assert.True(cf.TotalInflow >= 5_000_000, $"inflow={cf.TotalInflow}");
        Assert.Equal(cf.TotalInflow - cf.TotalOutflow, cf.NetCashFlow);
        Assert.NotEmpty(cf.Inflows);
        Assert.True(cf.NetCashFlow > 0, $"net={cf.NetCashFlow}");
    }

    [Fact]
    public void UserRole_IsManager_And_IsAccountant()
    {
        var admin = UserCompanyRole.Create(1, null, "SYSTEM_ADMIN");
        var manager = UserCompanyRole.Create(2, 10, "COMPANY_MANAGER");
        var accountant = UserCompanyRole.Create(3, 10, "ACCOUNTANT");
        var entry = UserCompanyRole.Create(4, 10, "ENTRY_USER");

        Assert.True(admin.IsManager);
        Assert.True(admin.IsAccountant);
        Assert.True(admin.CanEditVoucher);

        Assert.True(manager.IsManager);
        Assert.False(accountant.IsManager);
        Assert.True(accountant.IsAccountant);
        Assert.True(accountant.CanEditVoucher);
        Assert.False(accountant.IsManager);

        Assert.False(entry.IsManager);
        Assert.False(entry.IsAccountant);
        Assert.True(entry.CanEditVoucher);
    }

    [Fact]
    public void UserRole_Invalid_Throws()
    {
        Assert.Throws<DomainException>(() => UserCompanyRole.Create(0, null, "X"));
        Assert.Throws<DomainException>(() => UserCompanyRole.Create(1, null, "  "));
    }
}
