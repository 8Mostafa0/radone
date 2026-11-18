using Microsoft.EntityFrameworkCore;
using Npgsql;
using RadOne.Application.DTOs;
using RadOne.Domain.Entities;
using RadOne.Domain.Enums;
using RadOne.Domain.Primitives;
using RadOne.Infrastructure.Audit;
using RadOne.Infrastructure.Data;
using RadOne.Infrastructure.Numbering;
using RadOne.Infrastructure.Services;

namespace RadOne.Integration.Tests;

/// <summary>سناریوی کامل فاز ۱: شرکت → سال → سند → گزارش → ایمپورت.</summary>
public class AcceptanceScenarioTests : IAsyncLifetime
{
    private RadOneDbContext _db = null!;
    private string _cs = null!;

    public async Task InitializeAsync()
    {
        _cs = ConnectionStringProvider.GetTest();
        var options = new DbContextOptionsBuilder<RadOneDbContext>().UseNpgsql(_cs).Options;
        _db = new RadOneDbContext(options);
        try
        {
            await _db.Database.EnsureCreatedAsync();
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
        }
        catch (DbUpdateException)
        {
        }
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private async Task<(Company Company, FiscalYear Fy)> CreateCompanyAndYearAsync(string code)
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
    public async Task FullScenario_CreateVoucher_Post_Report()
    {
        var (company, fy) = await CreateCompanyAndYearAsync("ACC" + Guid.NewGuid().ToString("N")[..6]);

        var cash = Account.Create(company.Id, "1100", "صندوق", AccountType.Asset, AccountNature.Debit);
        var bank = Account.Create(company.Id, "1200", "بانک", AccountType.Asset, AccountNature.Debit);
        _db.Accounts.AddRange(cash, bank);
        await _db.SaveChangesAsync();

        var audit = new EfAuditWriter(_db);
        var allocator = new VoucherNumberAllocator(_db);
        var voucherService = new VoucherService(_db, audit, allocator);

        var dto = await voucherService.CreateAsync(new CreateVoucherRequest(
            company.Id, fy.Id, "1405/05/15", VoucherKind.Normal,
            "انتقال وجه", 1,
            new[]
            {
                new VoucherLineInput(bank.Id, 10_000_000, 0),
                new VoucherLineInput(cash.Id, 0, 10_000_000)
            }));

        Assert.Equal("1405-000001", dto.VoucherNoText);
        Assert.Equal(VoucherState.Draft, dto.State);
        Assert.Equal(10_000_000m, dto.TotalDebit);

        var posted = await voucherService.PostAsync(dto.Id, 1);
        Assert.Equal(VoucherState.Posted, posted.State);

        var reportService = new ReportService(_db);
        var trial = await reportService.TrialBalanceAsync(
            new ReportFilter(company.Id, fy.Id));

        var bankRow = trial.Rows.FirstOrDefault(r => r.AccountCode == "1200");
        Assert.NotNull(bankRow);
        Assert.Equal(10_000_000m, bankRow!.BalanceDebit);

        var journal = await reportService.GeneralLedgerAsync(
            new ReportFilter(company.Id, fy.Id));
        Assert.Equal(2, journal.Rows.Count);
        Assert.Equal(10_000_000m, journal.TotalDebit);
        Assert.Equal(10_000_000m, journal.TotalCredit);

        var logs = await _db.AuditLogs
            .Where(a => a.EventCode == "VOUCHER_POST" && a.EntityId == dto.Id)
            .CountAsync();
        Assert.True(logs >= 1);
    }

    [Fact]
    public async Task Rejected_Unbalanced_And_WrongDate()
    {
        var (company, fy) = await CreateCompanyAndYearAsync("REJ" + Guid.NewGuid().ToString("N")[..6]);
        var cash = Account.Create(company.Id, "1100", "صندوق", AccountType.Asset, AccountNature.Debit);
        var bank = Account.Create(company.Id, "1200", "بانک", AccountType.Asset, AccountNature.Debit);
        _db.Accounts.AddRange(cash, bank);
        await _db.SaveChangesAsync();

        var audit = new EfAuditWriter(_db);
        var allocator = new VoucherNumberAllocator(_db);
        var service = new VoucherService(_db, audit, allocator);

        await Assert.ThrowsAsync<DomainException>(() =>
            service.CreateAsync(new CreateVoucherRequest(
                company.Id, fy.Id, "1405/05/15", VoucherKind.Normal, null, 1,
                new[]
                {
                    new VoucherLineInput(bank.Id, 1000, 0),
                    new VoucherLineInput(cash.Id, 0, 500)
                })));

        await Assert.ThrowsAsync<DomainException>(() =>
            service.CreateAsync(new CreateVoucherRequest(
                company.Id, fy.Id, "1404/12/29", VoucherKind.Normal, null, 1,
                new[]
                {
                    new VoucherLineInput(bank.Id, 1000, 0),
                    new VoucherLineInput(cash.Id, 0, 1000)
                })));
    }

    [Fact]
    public async Task Import_PreviewErrors_ThenCommitValid()
    {
        var (company, fy) = await CreateCompanyAndYearAsync("IMP" + Guid.NewGuid().ToString("N")[..6]);
        var cash = Account.Create(company.Id, "1100", "صندوق", AccountType.Asset, AccountNature.Debit);
        var bank = Account.Create(company.Id, "1200", "بانک", AccountType.Asset, AccountNature.Debit);
        _db.Accounts.AddRange(cash, bank);
        await _db.SaveChangesAsync();

        var audit = new EfAuditWriter(_db);
        var allocator = new VoucherNumberAllocator(_db);
        var voucherService = new VoucherService(_db, audit, allocator);
        var import = new ImportService(_db, voucherService, audit);

        var csv = string.Join("\n",
            "تاریخ,شرح,حساب_بدهکار,حساب_بستانکار,مبلغ,کد_طرف",
            "1405/03/01,درست,1100,1200,500000,",
            "1405/03/02,حساب غلط,9999,1200,100,",
            "1405/13/01,تاریخ غلط,1100,1200,100,",
            "1405/03/03,مبلغ غلط,1100,1200,abc,");

        var preview = await import.PreviewAsync(company.Id, csv);
        Assert.True(preview.TotalRows >= 4, $"TotalRows={preview.TotalRows}");
        Assert.Equal(1, preview.ValidRows);
        Assert.True(preview.InvalidRows >= 3, $"InvalidRows={preview.InvalidRows}");
        Assert.Contains(preview.Errors, e => e.Message.Contains("9999"));

        var result = await import.CommitAsync(new CommitImportRequest(
            company.Id, fy.Id, 1, preview.ValidDrafts));
        Assert.Equal(1, result.CreatedCount);
        Assert.Single(result.VoucherNumbers);
    }

    [Fact]
    public async Task ClosingAndOpening_AutoVouchers()
    {
        var (company, fy) = await CreateCompanyAndYearAsync("CLS" + Guid.NewGuid().ToString("N")[..6]);

        var cash = Account.Create(company.Id, "1100", "صندوق", AccountType.Asset, AccountNature.Debit);
        var revenue = Account.Create(company.Id, "4100", "فروش", AccountType.Revenue, AccountNature.Credit);
        var expense = Account.Create(company.Id, "5100", "خرید", AccountType.Expense, AccountNature.Debit);
        var pl = Account.Create(company.Id, "3900", "سود/زیان سال جاری", AccountType.Equity, AccountNature.Credit);
        _db.Accounts.AddRange(cash, revenue, expense, pl);
        await _db.SaveChangesAsync();

        var audit = new EfAuditWriter(_db);
        var allocator = new VoucherNumberAllocator(_db);
        var voucherService = new VoucherService(_db, audit, allocator);
        var auto = new AutoVoucherAppService(_db, voucherService, audit);

        await voucherService.CreateAsync(new CreateVoucherRequest(
            company.Id, fy.Id, "1405/06/01", VoucherKind.Normal, "فروش", 1,
            new[]
            {
                new VoucherLineInput(cash.Id, 20_000_000, 0),
                new VoucherLineInput(revenue.Id, 0, 20_000_000)
            }));

        await voucherService.CreateAsync(new CreateVoucherRequest(
            company.Id, fy.Id, "1405/06/02", VoucherKind.Normal, "خرید", 1,
            new[]
            {
                new VoucherLineInput(expense.Id, 8_000_000, 0),
                new VoucherLineInput(cash.Id, 0, 8_000_000)
            }));

        foreach (var v in await _db.Vouchers
                     .Where(v => v.CompanyId == company.Id && v.State == VoucherState.Draft)
                     .ToListAsync())
        {
            v.Post(1);
        }
        await _db.SaveChangesAsync();

        var preview = await auto.BuildClosingPreviewAsync(fy.Id);
        Assert.NotEmpty(preview.Lines);
        Assert.Equal(preview.TotalDebit, preview.TotalCredit);

        var closing = await auto.CommitClosingAsync(fy.Id, 1);
        Assert.Equal(VoucherKind.Closing, closing.Kind);
        Assert.True(closing.TotalDebit > 0);

        await Assert.ThrowsAsync<DomainException>(() =>
            auto.BuildClosingPreviewAsync(fy.Id));
    }

    [Fact]
    public async Task FiscalYear_CloseBlocksVoucher()
    {
        var (company, fy) = await CreateCompanyAndYearAsync("FYC" + Guid.NewGuid().ToString("N")[..6]);
        var cash = Account.Create(company.Id, "1100", "صندوق", AccountType.Asset, AccountNature.Debit);
        var bank = Account.Create(company.Id, "1200", "بانک", AccountType.Asset, AccountNature.Debit);
        _db.Accounts.AddRange(cash, bank);
        await _db.SaveChangesAsync();

        var audit = new EfAuditWriter(_db);
        var allocator = new VoucherNumberAllocator(_db);
        var voucherService = new VoucherService(_db, audit, allocator);
        var yearService = new FiscalYearService(_db, audit);

        await yearService.CloseAsync(fy.Id, 1, "پایان سال");
        var closed = await _db.FiscalYears.FirstAsync(f => f.Id == fy.Id);
        Assert.Equal(FiscalYearStatus.Closed, closed.Status);

        await Assert.ThrowsAsync<DomainException>(() =>
            voucherService.CreateAsync(new CreateVoucherRequest(
                company.Id, fy.Id, "1405/07/01", VoucherKind.Normal, null, 1,
                new[]
                {
                    new VoucherLineInput(bank.Id, 100, 0),
                    new VoucherLineInput(cash.Id, 0, 100)
                })));

        var reportService = new ReportService(_db);
        var trial = await reportService.TrialBalanceAsync(
            new ReportFilter(company.Id, fy.Id));
        Assert.NotNull(trial);
    }
}
