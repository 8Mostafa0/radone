using Microsoft.EntityFrameworkCore;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.Domain.Enums;
using RadOne.Domain.Primitives;

namespace RadOne.Infrastructure.Services;

public sealed class FinancialStatementService : IFinancialStatementService
{
    private readonly Data.RadOneDbContext _db;

    public FinancialStatementService(Data.RadOneDbContext db) => _db = db;

    public async Task<ProfitLossReport> ProfitLossAsync(FinancialReportFilter filter, CancellationToken ct = default)
    {
        var (company, fy, fromDate, toDate) = await ResolveAsync(filter, ct);

        var accounts = await _db.Accounts.AsNoTracking()
            .Where(a => a.CompanyId == company.Id && a.IsActive &&
                        (a.AccountType == AccountType.Revenue || a.AccountType == AccountType.Expense))
            .OrderBy(a => a.Code)
            .ToListAsync(ct);

        var balances = await ComputeBalancesAsync(company.Id, fromDate, toDate, ct);

        var revenues = new List<ProfitLossLine>();
        var expenses = new List<ProfitLossLine>();

        foreach (var a in accounts)
        {
            balances.TryGetValue(a.Id, out var bal);
            // bal = debit - credit؛ درآمد معمولاً بستانکار (منفی bal)، هزینه بدهکار (مثبت bal)
            if (a.AccountType == AccountType.Revenue)
            {
                var amount = -bal; // درآمد مثبت
                if (amount != 0)
                    revenues.Add(new ProfitLossLine(a.Code, a.Name, amount));
            }
            else
            {
                var amount = bal; // هزینه مثبت
                if (amount != 0)
                    expenses.Add(new ProfitLossLine(a.Code, a.Name, amount));
            }
        }

        var totalRev = revenues.Sum(r => r.Amount);
        var totalExp = expenses.Sum(e => e.Amount);

        return new ProfitLossReport(
            company.Name, fy.Label, fromDate.ToString(), toDate.ToString(),
            revenues, expenses, totalRev, totalExp, totalRev - totalExp);
    }

    public async Task<BalanceSheetReport> BalanceSheetAsync(FinancialReportFilter filter, CancellationToken ct = default)
    {
        var (company, fy, fromDate, toDate) = await ResolveAsync(filter, ct);

        var accounts = await _db.Accounts.AsNoTracking()
            .Where(a => a.CompanyId == company.Id && a.IsActive &&
                        (a.AccountType == AccountType.Asset ||
                         a.AccountType == AccountType.Liability ||
                         a.AccountType == AccountType.Equity))
            .OrderBy(a => a.Code)
            .ToListAsync(ct);

        // مانده تا تاریخ پایان
        var balances = await ComputeBalancesAsync(company.Id, null, toDate, ct);

        var assets = new List<BalanceSheetLine>();
        var liabilities = new List<BalanceSheetLine>();
        var equity = new List<BalanceSheetLine>();

        foreach (var a in accounts)
        {
            balances.TryGetValue(a.Id, out var bal); // debit - credit
            if (bal == 0)
                continue;

            switch (a.AccountType)
            {
                case AccountType.Asset:
                    // دارایی: بدهکار مثبت
                    assets.Add(new BalanceSheetLine(a.Code, a.Name, bal > 0 ? bal : 0));
                    if (bal < 0)
                        liabilities.Add(new BalanceSheetLine(a.Code, a.Name, -bal));
                    break;
                case AccountType.Liability:
                    // بدهی: بستانکار → مانده منفی bal → مثبت
                    liabilities.Add(new BalanceSheetLine(a.Code, a.Name, bal < 0 ? -bal : 0));
                    if (bal > 0)
                        assets.Add(new BalanceSheetLine(a.Code, a.Name, bal));
                    break;
                case AccountType.Equity:
                    equity.Add(new BalanceSheetLine(a.Code, a.Name, bal < 0 ? -bal : bal));
                    break;
            }
        }

        var totalA = assets.Sum(a => a.Amount);
        var totalL = liabilities.Sum(l => l.Amount);
        var totalE = equity.Sum(e => e.Amount);

        return new BalanceSheetReport(
            company.Name, fy.Label, toDate.ToString(),
            assets, liabilities, equity,
            totalA, totalL, totalE,
            Math.Abs(totalA - (totalL + totalE)) < 0.5m);
    }

    private async Task<(Domain.Entities.Company Company, Domain.Entities.FiscalYear Fy, SolarDate From, SolarDate To)>
        ResolveAsync(FinancialReportFilter filter, CancellationToken ct)
    {
        var company = await _db.Companies.AsNoTracking()
            .FirstAsync(c => c.Id == filter.CompanyId, ct);
        var fy = await _db.FiscalYears.AsNoTracking()
            .FirstAsync(f => f.Id == filter.FiscalYearId, ct);

        var fromDate = string.IsNullOrWhiteSpace(filter.FromDate)
            ? fy.StartDate
            : VoucherService.ParseSolarDate(filter.FromDate);
        var toDate = string.IsNullOrWhiteSpace(filter.ToDate)
            ? fy.EndDate
            : VoucherService.ParseSolarDate(filter.ToDate);

        return (company, fy, fromDate, toDate);
    }

    private async Task<Dictionary<long, decimal>> ComputeBalancesAsync(
        long companyId, SolarDate? from, SolarDate to, CancellationToken ct)
    {
        var q = _db.VoucherLines.AsNoTracking()
            .Join(_db.Vouchers.AsNoTracking(),
                l => l.VoucherId, v => v.Id,
                (l, v) => new
                {
                    l.AccountId, Debit = l.Debit.Value, Credit = l.Credit.Value,
                    v.CompanyId, v.State, v.DeletedAt, v.VoucherDate
                })
            .Where(x => x.CompanyId == companyId &&
                        x.DeletedAt == null &&
                        (x.State == VoucherState.Posted || x.State == VoucherState.Reconciled) &&
                        x.VoucherDate <= to);

        if (from is SolarDate f)
            q = q.Where(x => x.VoucherDate >= f);

        var raw = await q
            .Select(x => new { x.AccountId, x.Debit, x.Credit })
            .ToListAsync(ct);

        return raw
            .GroupBy(x => x.AccountId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Debit) - g.Sum(x => x.Credit));
    }
}

public sealed class DashboardService : IDashboardService
{
    private readonly Data.RadOneDbContext _db;

    public DashboardService(Data.RadOneDbContext db) => _db = db;

    public async Task<DashboardDto> GetAsync(long companyId, long? fiscalYearId, CancellationToken ct = default)
    {
        var fy = fiscalYearId is long fid
            ? await _db.FiscalYears.AsNoTracking().FirstAsync(f => f.Id == fid, ct)
            : await _db.FiscalYears.AsNoTracking()
                .FirstOrDefaultAsync(f => f.CompanyId == companyId && f.Status == FiscalYearStatus.Active, ct);

        if (fy is null)
        {
            return new DashboardDto(0, 0, 0, 0, 0, 0, 0, 0, 0,
                Array.Empty<RecentVoucherDto>(), "—", "بدون سال فعال");
        }

        // جمع اسناد قطعی سال
        var posted = await _db.Vouchers.AsNoTracking()
            .Where(v => v.CompanyId == companyId &&
                        v.FiscalYearId == fy.Id &&
                        v.DeletedAt == null &&
                        (v.State == VoucherState.Posted || v.State == VoucherState.Reconciled))
            .Select(v => new { v.TotalDebit, v.TotalCredit, v.VoucherDate })
            .ToListAsync(ct);

        var totalD = posted.Sum(p => p.TotalDebit.Value);
        var totalC = posted.Sum(p => p.TotalCredit.Value);

        var now = SolarDate.Today;
        var monthStart = new SolarDate(now.Year, now.Month, 1);
        var thisMonth = posted.Count(p => p.VoucherDate >= monthStart);

        var draftCount = await _db.Vouchers.AsNoTracking()
            .CountAsync(v => v.CompanyId == companyId &&
                             v.FiscalYearId == fy.Id &&
                             v.DeletedAt == null &&
                             v.State == VoucherState.Draft, ct);

        var accountCount = await _db.Accounts.AsNoTracking()
            .CountAsync(a => a.CompanyId == companyId && a.IsActive, ct);
        var partyCount = await _db.Parties.AsNoTracking()
            .CountAsync(p => p.CompanyId == companyId && p.DeletedAt == null, ct);

        // درآمد/هزینه سال (از مانده حساب‌ها)
        var plAccounts = await _db.Accounts.AsNoTracking()
            .Where(a => a.CompanyId == companyId && a.IsActive &&
                        (a.AccountType == AccountType.Revenue || a.AccountType == AccountType.Expense))
            .Select(a => a.Id)
            .ToListAsync(ct);

        var plBalances = await _db.VoucherLines.AsNoTracking()
            .Join(_db.Vouchers.AsNoTracking(),
                l => l.VoucherId, v => v.Id,
                (l, v) => new { l.AccountId, Debit = l.Debit.Value, Credit = l.Credit.Value, v.CompanyId, v.FiscalYearId, v.State, v.DeletedAt })
            .Where(x => x.CompanyId == companyId &&
                        x.FiscalYearId == fy.Id &&
                        x.DeletedAt == null &&
                        (x.State == VoucherState.Posted || x.State == VoucherState.Reconciled) &&
                        plAccounts.Contains(x.AccountId))
            .Select(x => new { x.AccountId, x.Debit, x.Credit })
            .ToListAsync(ct);

        var byAccount = plBalances.GroupBy(x => x.AccountId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Debit) - g.Sum(x => x.Credit));

        var revenue = 0m;
        var expense = 0m;
        foreach (var a in await _db.Accounts.AsNoTracking()
                     .Where(a => plAccounts.Contains(a.Id))
                     .ToListAsync(ct))
        {
            byAccount.TryGetValue(a.Id, out var bal);
            if (a.AccountType == AccountType.Revenue)
                revenue += -bal;
            else
                expense += bal;
        }

        // آخرین اسناد
        var recentIds = await _db.Vouchers.AsNoTracking()
            .Where(v => v.CompanyId == companyId && v.DeletedAt == null)
            .OrderByDescending(v => v.VoucherDate)
            .ThenByDescending(v => v.VoucherNo)
            .Take(5)
            .Select(v => v.Id)
            .ToListAsync(ct);

        var recent = new List<RecentVoucherDto>();
        foreach (var id in recentIds)
        {
            var v = await _db.Vouchers.AsNoTracking().FirstAsync(x => x.Id == id, ct);
            recent.Add(new RecentVoucherDto(
                v.Id, v.VoucherNoText, v.VoucherDate.ToString(),
                v.Kind.ToString(), v.State.ToString(),
                v.TotalDebit.Value, v.Description));
        }

        return new DashboardDto(
            totalD, totalC, thisMonth, draftCount,
            accountCount, partyCount,
            revenue, expense, revenue - expense,
            recent, fy.Label, fy.Status.ToString());
    }
}
