using Microsoft.EntityFrameworkCore;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.Domain.Entities;
using RadOne.Domain.Enums;
using RadOne.Domain.Primitives;

namespace RadOne.Infrastructure.Services;

public sealed class ReportService : IReportService
{
    private readonly Data.RadOneDbContext _db;

    public ReportService(Data.RadOneDbContext db) => _db = db;

    public async Task<TrialBalanceReport> TrialBalanceAsync(ReportFilter filter, CancellationToken ct = default)
    {
        var (company, fy, fromDate, toDate) = await ResolveAsync(filter, ct);

        var opening = await BalanceMapAsync(company.Id, null, fromDate, includeToDate: false, ct);
        var movement = await BalanceMapAsync(company.Id, fromDate, toDate, includeToDate: true, ct);

        var accounts = await _db.Accounts.AsNoTracking()
            .Where(a => a.CompanyId == company.Id && a.IsActive)
            .OrderBy(a => a.Code)
            .ToListAsync(ct);

        var rows = new List<TrialBalanceRow>();
        foreach (var a in accounts)
        {
            var (oDebit, oCredit) = opening.TryGetValue(a.Id, out var pair) ? pair : (0m, 0m);
            var (mDebit, mCredit) = movement.TryGetValue(a.Id, out var mv) ? mv : (0m, 0m);

            var totalD = oDebit + mDebit;
            var totalC = oCredit + mCredit;
            var balance = totalD - totalC;

            rows.Add(new TrialBalanceRow(
                a.Code, a.Name, a.AccountType.ToString(), a.Nature.ToString(),
                totalD, totalC,
                balance > 0 ? balance : 0,
                balance < 0 ? -balance : 0));
        }

        rows = rows
            .Where(r => r.TotalDebit != 0 || r.TotalCredit != 0 ||
                        r.BalanceDebit != 0 || r.BalanceCredit != 0)
            .ToList();

        return new TrialBalanceReport(
            company.Name, fy.Label, fromDate.ToString(), toDate.ToString(), rows,
            rows.Sum(r => r.TotalDebit),
            rows.Sum(r => r.TotalCredit));
    }

    public async Task<JournalReport> GeneralLedgerAsync(ReportFilter filter, CancellationToken ct = default)
    {
        var (company, fy, fromDate, toDate) = await ResolveAsync(filter, ct);

        var voucherIds = await _db.Vouchers.AsNoTracking()
            .Where(v => v.CompanyId == company.Id &&
                        v.DeletedAt == null &&
                        (v.State == VoucherState.Posted || v.State == VoucherState.Reconciled) &&
                        v.VoucherDate >= fromDate &&
                        v.VoucherDate <= toDate)
            .Select(v => v.Id)
            .ToListAsync(ct);

        var lines = await _db.VoucherLines.AsNoTracking()
            .Where(l => voucherIds.Contains(l.VoucherId))
            .ToListAsync(ct);

        var vouchers = await _db.Vouchers.AsNoTracking()
            .Where(v => voucherIds.Contains(v.Id))
            .ToDictionaryAsync(v => v.Id, v => v, ct);

        var accountIds = lines.Select(l => l.AccountId).Distinct().ToList();
        var accounts = await _db.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => new { a.Code, a.Name }, ct);

        var partyIds = lines.Where(l => l.PartyId != null).Select(l => l.PartyId!.Value).Distinct().ToList();
        var parties = partyIds.Count == 0
            ? new Dictionary<long, string>()
            : await _db.Parties.AsNoTracking()
                .Where(p => partyIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, p => p.Name, ct);

        var rows = new List<JournalRow>();
        foreach (var vid in voucherIds)
        {
            var v = vouchers[vid];
            var vLines = lines.Where(l => l.VoucherId == vid).OrderBy(l => l.LineNo);
            foreach (var l in vLines)
            {
                accounts.TryGetValue(l.AccountId, out var acc);
                string? partyName = null;
                if (l.PartyId is long pid)
                    parties.TryGetValue(pid, out partyName);

                rows.Add(new JournalRow(
                    v.VoucherDate.ToString(),
                    v.VoucherNoText,
                    v.Kind.ToString(),
                    v.State.ToString(),
                    l.Description ?? "",
                    acc?.Code ?? "?",
                    acc?.Name ?? "?",
                    partyName,
                    l.Debit.Value,
                    l.Credit.Value,
                    v.Description));
            }
        }

        rows = rows
            .OrderBy(r => r.Date)
            .ThenBy(r => r.VoucherNo)
            .ToList();

        return new JournalReport(
            company.Name, fy.Label, fromDate.ToString(), toDate.ToString(), rows,
            rows.Sum(r => r.Debit),
            rows.Sum(r => r.Credit));
    }

    public async Task<AccountBalanceReport> AccountBalancesAsync(ReportFilter filter, CancellationToken ct = default)
    {
        var (company, fy, fromDate, toDate) = await ResolveAsync(filter, ct);

        var opening = await BalanceMapAsync(company.Id, null, fromDate, includeToDate: false, ct);
        var movement = await BalanceMapAsync(company.Id, fromDate, toDate, includeToDate: true, ct);

        var accounts = await _db.Accounts.AsNoTracking()
            .Where(a => a.CompanyId == company.Id && a.IsActive)
            .OrderBy(a => a.Code)
            .ToListAsync(ct);

        var rows = new List<BalanceRow>();
        foreach (var a in accounts)
        {
            var (oD, oC) = opening.TryGetValue(a.Id, out var op) ? op : (0m, 0m);
            var (mD, mC) = movement.TryGetValue(a.Id, out var mv) ? mv : (0m, 0m);

            var cD = oD + mD;
            var cC = oC + mC;
            var bal = cD - cC;

            if (oD == 0 && oC == 0 && mD == 0 && mC == 0)
                continue;

            rows.Add(new BalanceRow(
                a.Code, a.Name, a.AccountType.ToString(),
                oD, oC, mD, mC,
                bal > 0 ? bal : 0,
                bal < 0 ? -bal : 0));
        }

        return new AccountBalanceReport(company.Name, fy.Label, toDate.ToString(), rows);
    }

    public async Task<CashFlowReport> CashFlowAsync(ReportFilter filter, CancellationToken ct = default)
    {
        var (company, fy, fromDate, toDate) = await ResolveAsync(filter, ct);

        // حساب‌های نقدی/بانک (دارایی‌های نقدی): کد 11 صندوق، 12 بانک یا نام حاوی صندوق/بانک/نقد
        var cashAccounts = await _db.Accounts.AsNoTracking()
            .Where(a => a.CompanyId == company.Id && a.IsActive && a.AccountType == AccountType.Asset)
            .Where(a => a.Code.StartsWith("11") || a.Code.StartsWith("12") ||
                        a.Name.Contains("صندوق") || a.Name.Contains("بانک") || a.Name.Contains("نقد"))
            .ToListAsync(ct);
        var cashIds = cashAccounts.Select(a => a.Id).ToList();

        var balances = await BalanceMapAsync(company.Id, fromDate, toDate, includeToDate: true, ct);

        var inflows = new List<CashFlowLine>();
        var outflows = new List<CashFlowLine>();

        foreach (var a in cashAccounts)
        {
            var pair = balances.TryGetValue(a.Id, out var v) ? v : (0m, 0m);
            var mD = pair.Item1;
            var mC = pair.Item2;
            var net = mD - mC;
            if (net > 0)
                inflows.Add(new CashFlowLine(a.Code, a.Name, net, 0));
            else if (net < 0)
                outflows.Add(new CashFlowLine(a.Code, a.Name, 0, -net));
        }

        var totalIn = inflows.Sum(i => i.Inflow);
        var totalOut = outflows.Sum(o => o.Outflow);

        return new CashFlowReport(
            company.Name, fy.Label, fromDate.ToString(), toDate.ToString(),
            inflows, outflows, totalIn, totalOut, totalIn - totalOut);
    }


    private async Task<(Company Company, FiscalYear Fy, SolarDate From, SolarDate To)>
        ResolveAsync(ReportFilter filter, CancellationToken ct)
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

    private async Task<Dictionary<long, (decimal Debit, decimal Credit)>> BalanceMapAsync(
        long companyId, SolarDate? from, SolarDate to, bool includeToDate, CancellationToken ct)
    {
        var q = _db.VoucherLines.AsNoTracking()
            .Join(_db.Vouchers.AsNoTracking(),
                l => l.VoucherId, v => v.Id,
                (l, v) => new
                {
                    l.AccountId, l.Debit, l.Credit,
                    v.CompanyId, v.State, v.DeletedAt, v.VoucherDate
                })
            .Where(x => x.CompanyId == companyId &&
                        x.DeletedAt == null &&
                        (x.State == VoucherState.Posted || x.State == VoucherState.Reconciled));

        if (from is SolarDate f)
            q = q.Where(x => x.VoucherDate >= f);
        if (includeToDate)
            q = q.Where(x => x.VoucherDate <= to);
        else
            q = q.Where(x => x.VoucherDate < to);

        var raw = await q
            .Select(x => new { x.AccountId, Debit = x.Debit.Value, Credit = x.Credit.Value })
            .ToListAsync(ct);

        return raw
            .GroupBy(x => x.AccountId)
            .ToDictionary(
                g => g.Key,
                g => (g.Sum(x => x.Debit), g.Sum(x => x.Credit)));
    }
}
