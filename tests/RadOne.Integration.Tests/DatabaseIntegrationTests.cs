using Microsoft.EntityFrameworkCore;
using RadOne.Domain.Entities;
using RadOne.Domain.Enums;
using RadOne.Domain.Primitives;
using RadOne.Domain.Services;
using RadOne.Infrastructure.Audit;
using RadOne.Infrastructure.Data;
using RadOne.Infrastructure.Numbering;
using RadOne.Infrastructure.Security;

namespace RadOne.Integration.Tests;

/// <summary>
/// تست‌های یکپارچه روی PostgreSQL محلی.
/// نیاز: دیتابیس radone_test و seed (یا EnsureCreated).
/// </summary>
public class DatabaseIntegrationTests : IAsyncLifetime
{
    private RadOneDbContext _db = null!;

    public async Task InitializeAsync()
    {
        // اتصال به دیتابیس تست
        var cs = ConnectionStringProvider.GetTest();
        var options = new DbContextOptionsBuilder<RadOneDbContext>()
            .UseNpgsql(cs)
            .Options;
        _db = new RadOneDbContext(options);
        try
        {
            await _db.Database.EnsureCreatedAsync();
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == "23505")
        {
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException)
        {
        }
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task CanConnect_And_HasSchema()
    {
        Assert.True(await _db.Database.CanConnectAsync());
        Assert.True(await _db.Companies.CountAsync() >= 0);
    }

    [Fact]
    public async Task UniqueActiveFiscalYear_EnforcedByDatabase()
    {
        var company = Company.Create("T" + Guid.NewGuid().ToString("N")[..8], "شرکت تست");
        _db.Companies.Add(company);
        await _db.SaveChangesAsync();

        var fy1 = FiscalYear.Create(company.Id, "1405",
            new SolarDate(1405, 1, 1), new SolarDate(1405, 12, 29));
        fy1.Activate(1, false);
        _db.FiscalYears.Add(fy1);
        await _db.SaveChangesAsync();

        var fy2 = FiscalYear.Create(company.Id, "1406",
            new SolarDate(1406, 1, 1), new SolarDate(1406, 12, 29));
        fy2.Activate(1, false); // در حافظه مجاز است
        _db.FiscalYears.Add(fy2);

        // قید دیتابیس باید رد کند
        await Assert.ThrowsAsync<DbUpdateException>(() => _db.SaveChangesAsync());
    }

    [Fact]
    public async Task AuditWriter_PersistsEvent()
    {
        var writer = new EfAuditWriter(_db);
        await writer.WriteAsync(
            "VOUCHER_POST", "Voucher", 999,
            actorUserId: 1, actorUsername: "tester",
            companyId: null,
            after: new { state = "Posted" });

        var log = await _db.AuditLogs
            .Where(a => a.EventCode == "VOUCHER_POST" && a.EntityId == 999)
            .OrderByDescending(a => a.Id)
            .FirstAsync();

        Assert.Contains("Posted", log.AfterJson);
        Assert.Equal("tester", log.ActorUsername);
    }

    [Fact]
    public void PasswordHasher_RoundTrip()
    {
        var hash = PasswordHasher.Hash("RadOne@1405");
        Assert.True(PasswordHasher.Verify("RadOne@1405", hash));
        Assert.False(PasswordHasher.Verify("wrong", hash));
        Assert.False(PasswordHasher.Verify("RadOne@1405", "garbage"));
    }

    [Fact]
    public async Task NumberingAllocator_NoDuplicates_Sequential()
    {
        var company = Company.Create("N" + Guid.NewGuid().ToString("N")[..8], "شرکت شماره");
        _db.Companies.Add(company);
        await _db.SaveChangesAsync();

        var fy = FiscalYear.Create(company.Id, "1405",
            new SolarDate(1405, 1, 1), new SolarDate(1405, 12, 29));
        _db.FiscalYears.Add(fy);
        await _db.SaveChangesAsync();

        var rule = NumberingRule.Create(
            company.Id, NumberingMode.YearPrefix,
            new SolarDate(1405, 1, 1), createdBy: 1,
            padding: 6, prefixFormat: "{year}-");

        var allocator = new VoucherNumberAllocator(_db);
        var results = new List<(long N, string T)>();

        for (var i = 0; i < 5; i++)
        {
            var draft = Voucher.CreateDraft(company.Id, fy.Id, new SolarDate(1405, 1, 1), 1);
            draft.AddLine(1, new Money(100), Money.Zero);
            draft.AddLine(2, Money.Zero, new Money(100));

            var (n, t, _) = await allocator.AllocateAndSaveAsync(draft, rule, 1405);
            results.Add((n, t));
        }

        Assert.Equal(5, results.Select(r => r.N).Distinct().Count());
        Assert.Equal(new long[] { 1, 2, 3, 4, 5 }, results.Select(r => r.N).OrderBy(x => x));
        Assert.Equal("1405-000001", results[0].T);
        Assert.Equal("1405-000005", results[4].T);
    }

    [Fact]
    public async Task NumberingAllocator_Concurrent_NoDuplicates()
    {
        var company = Company.Create("C" + Guid.NewGuid().ToString("N")[..8], "شرکت همزمان");
        _db.Companies.Add(company);
        await _db.SaveChangesAsync();

        var fy = FiscalYear.Create(company.Id, "1405",
            new SolarDate(1405, 1, 1), new SolarDate(1405, 12, 29));
        _db.FiscalYears.Add(fy);
        await _db.SaveChangesAsync();

        var rule = NumberingRule.Create(
            company.Id, NumberingMode.PerYearFrom1,
            new SolarDate(1405, 1, 1), createdBy: 1);

        var cs = ConnectionStringProvider.GetTest();
        var opts = new DbContextOptionsBuilder<RadOneDbContext>().UseNpgsql(cs).Options;

        var tasks = Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var db = new RadOneDbContext(opts);
            var alloc = new VoucherNumberAllocator(db);
            var draft = Voucher.CreateDraft(company.Id, fy.Id, new SolarDate(1405, 1, 1), 1);
            draft.AddLine(1, new Money(10), Money.Zero);
            draft.AddLine(2, Money.Zero, new Money(10));
            return await alloc.AllocateAndSaveAsync(draft, rule, 1405);
        });

        var results = await Task.WhenAll(tasks);
        var numbers = results.Select(r => r.Number).ToList();

        Assert.Equal(8, numbers.Distinct().Count());
        Assert.Equal(8, await _db.Vouchers.CountAsync(v => v.CompanyId == company.Id));
    }

    [Fact]
    public async Task Voucher_PersistWithLines_RoundTrip()
    {
        var company = Company.Create("V" + Guid.NewGuid().ToString("N")[..8], "شرکت سند");
        _db.Companies.Add(company);
        await _db.SaveChangesAsync();

        var fy = FiscalYear.Create(company.Id, "1405",
            new SolarDate(1405, 1, 1), new SolarDate(1405, 12, 29));
        _db.FiscalYears.Add(fy);
        await _db.SaveChangesAsync();

        var v = Voucher.CreateDraft(company.Id, fy.Id, new SolarDate(1405, 3, 1), 1);
        v.AssignNumber(1, "000001");
        v.AddLine(100, new Money(1_500_000), Money.Zero, description: "نقد");
        v.AddLine(200, Money.Zero, new Money(1_500_000), description: "بانک");
        v.Post(1);

        _db.Vouchers.Add(v);
        await _db.SaveChangesAsync();

        var loaded = await _db.Vouchers
            .Include("_lines")
            .FirstAsync(x => x.Id == v.Id);

        Assert.Equal(VoucherState.Posted, loaded.State);
        Assert.Equal(2, loaded.Lines.Count);
        Assert.Equal(new Money(1_500_000), loaded.TotalDebit);
        Assert.Equal(new Money(1_500_000), loaded.TotalCredit);
        Assert.Equal(new SolarDate(1405, 3, 1), loaded.VoucherDate);
    }
}
