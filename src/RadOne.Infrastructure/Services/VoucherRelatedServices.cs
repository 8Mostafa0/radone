using Microsoft.EntityFrameworkCore;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.Domain.Entities;
using RadOne.Domain.Enums;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Infrastructure.Services;

public sealed class AutoVoucherAppService : IAutoVoucherService
{
    private readonly Data.RadOneDbContext _db;
    private readonly IVoucherService _vouchers;
    private readonly Audit.IAuditWriter _audit;

    public AutoVoucherAppService(
        Data.RadOneDbContext db,
        IVoucherService vouchers,
        Audit.IAuditWriter audit)
    {
        _db = db;
        _vouchers = vouchers;
        _audit = audit;
    }

    public async Task<ClosingPreviewDto> BuildClosingPreviewAsync(long fiscalYearId, CancellationToken ct = default)
    {
        var fy = await _db.FiscalYears.FirstAsync(f => f.Id == fiscalYearId, ct);

        if (Domain.Services.AutoVoucherService.HasClosingVoucher(
                await _db.Vouchers.Where(v => v.FiscalYearId == fiscalYearId).ToListAsync(ct),
                fiscalYearId))
            throw new DomainException(ErrorCodes.VoucherAlreadyHasClosing,
                $"سند اختتامیه سال {fy.Label} قبلاً ساخته شده — فهرست اسناد را ببینید.");

        var accounts = await _db.Accounts
            .Where(a => a.CompanyId == fy.CompanyId)
            .ToListAsync(ct);

        var balances = await ComputeBalancesAsync(fy.CompanyId, fiscalYearId, ct);
        var lines = Domain.Services.AutoVoucherService.BuildClosingPreview(accounts, balances);

        var mapped = lines.Select(l => new PreviewLineDto(
            l.AccountId, l.AccountCode, l.AccountName,
            l.Debit.Value, l.Credit.Value, null)).ToList();

        return new ClosingPreviewDto(
            fiscalYearId, fy.Label, mapped,
            mapped.Sum(l => l.Debit), mapped.Sum(l => l.Credit));
    }

    public async Task<VoucherDto> CommitClosingAsync(long fiscalYearId, long actorUserId, CancellationToken ct = default)
    {
        var preview = await BuildClosingPreviewAsync(fiscalYearId, ct);
        var fy = await _db.FiscalYears.FirstAsync(f => f.Id == fiscalYearId, ct);

        var profitLoss = await _db.Accounts
            .Where(a => a.CompanyId == fy.CompanyId && a.IsActive &&
                        (a.Code == "3900" || a.Name.Contains("سود/زیان")))
            .OrderBy(a => a.Code == "3900" ? 0 : 1)
            .FirstOrDefaultAsync(ct)
            ?? throw new DomainException(ErrorCodes.AccountCodeRequired,
                "حساب «سود/زیان سال جاری» در چارت وجود ندارد.");

        var lines = preview.Lines
            .Where(l => l.AccountId != -1)
            .Select(l => new VoucherLineInput(
                l.AccountId, l.Debit, l.Credit, null, "اختتامیه"))
            .ToList();

        var totalD = lines.Sum(l => l.Debit);
        var totalC = lines.Sum(l => l.Credit);
        if (totalD > totalC)
            lines.Add(new VoucherLineInput(profitLoss.Id, 0, totalD - totalC, null, "اختتامیه"));
        else if (totalC > totalD)
            lines.Add(new VoucherLineInput(profitLoss.Id, totalC - totalD, 0, null, "اختتامیه"));

        var lastDay = $"{fy.EndDate.Year:0000}/{fy.EndDate.Month:00}/{fy.EndDate.Day:00}";
        var dto = await _vouchers.CreateAsync(new CreateVoucherRequest(
            fy.CompanyId, fiscalYearId, lastDay, VoucherKind.Closing,
            $"سند اختتامیه سال {fy.Label}", actorUserId, lines,
            Origin: "Auto"), ct);

        await _audit.WriteAsync("AUTO_VOUCHER_CLOSING", "Voucher", dto.Id,
            actorUserId, null, fy.CompanyId,
            after: new { dto.VoucherNoText, Lines = lines.Count });

        return dto;
    }

    public async Task<OpeningPreviewDto> BuildOpeningPreviewAsync(long fiscalYearId, CancellationToken ct = default)
    {
        var fy = await _db.FiscalYears.FirstAsync(f => f.Id == fiscalYearId, ct);

        if (Domain.Services.AutoVoucherService.HasOpeningVoucher(
                await _db.Vouchers.Where(v => v.FiscalYearId == fiscalYearId).ToListAsync(ct),
                fiscalYearId))
            throw new DomainException(ErrorCodes.VoucherAlreadyHasOpening,
                $"سند افتتاحیه سال {fy.Label} قبلاً ساخته شده.");

        var accounts = await _db.Accounts
            .Where(a => a.CompanyId == fy.CompanyId && a.IsActive)
            .ToListAsync(ct);

        var balances = await ComputeCompanyBalancesUntilAsync(
            fy.CompanyId, fy.StartDate, ct);

        var permanent = accounts.Where(a => a.IsPermanent).ToList();
        var lines = Domain.Services.AutoVoucherService.BuildOpeningPreview(permanent, balances)
            .Select(l => new PreviewLineDto(
                l.AccountId, l.AccountCode, l.AccountName,
                0, 0, l.OpeningBalance.Value))
            .ToList();

        var closing = await _db.Vouchers.AsNoTracking()
            .Where(v => v.CompanyId == fy.CompanyId && v.Kind == VoucherKind.Closing)
            .OrderByDescending(v => v.Id)
            .Select(v => (long?)v.Id)
            .FirstOrDefaultAsync(ct);

        return new OpeningPreviewDto(fiscalYearId, fy.Label, closing, lines);
    }

    public async Task<VoucherDto> CommitOpeningAsync(long fiscalYearId, long actorUserId, CancellationToken ct = default)
    {
        var preview = await BuildOpeningPreviewAsync(fiscalYearId, ct);
        var fy = await _db.FiscalYears.FirstAsync(f => f.Id == fiscalYearId, ct);

        var lines = new List<VoucherLineInput>();
        foreach (var l in preview.Lines)
        {
            if (l.OpeningBalance is null || l.OpeningBalance == 0)
                continue;
            var bal = (decimal)l.OpeningBalance;
            if (bal > 0)
                lines.Add(new VoucherLineInput(l.AccountId, bal, 0, null, "افتتاحیه"));
            else
                lines.Add(new VoucherLineInput(l.AccountId, 0, -bal, null, "افتتاحیه"));
        }

        if (lines.Count == 0)
            throw new DomainException(ErrorCodes.VoucherHasNoLines,
                "مانده‌ای برای انتقال وجود ندارد.");

        var firstDay = $"{fy.StartDate.Year:0000}/{fy.StartDate.Month:00}/{fy.StartDate.Day:00}";
        var dto = await _vouchers.CreateAsync(new CreateVoucherRequest(
            fy.CompanyId, fiscalYearId, firstDay, VoucherKind.Opening,
            $"سند افتتاحیه سال {fy.Label}", actorUserId, lines,
            ReferenceVoucherId: preview.ReferenceClosingVoucherId,
            Origin: "Auto"), ct);

        await _audit.WriteAsync("AUTO_VOUCHER_OPENING", "Voucher", dto.Id,
            actorUserId, null, fy.CompanyId,
            after: new { dto.VoucherNoText, Lines = lines.Count });

        return dto;
    }

    private async Task<List<(long, Money)>> ComputeBalancesAsync(
        long companyId, long fiscalYearId, CancellationToken ct)
    {
        var raw = await _db.VoucherLines.AsNoTracking()
            .Join(_db.Vouchers.AsNoTracking(),
                l => l.VoucherId, v => v.Id,
                (l, v) => new { l.AccountId, Debit = l.Debit.Value, Credit = l.Credit.Value, v.FiscalYearId, v.CompanyId, v.State, v.DeletedAt })
            .Where(x => x.CompanyId == companyId &&
                        x.FiscalYearId == fiscalYearId &&
                        x.DeletedAt == null &&
                        (x.State == VoucherState.Posted || x.State == VoucherState.Reconciled))
            .Select(x => new { x.AccountId, x.Debit, x.Credit })
            .ToListAsync(ct);

        return raw
            .GroupBy(x => x.AccountId)
            .Select(g => (g.Key, new Money((long)(g.Sum(x => x.Debit) - g.Sum(x => x.Credit)))))
            .ToList();
    }

    private async Task<List<(long, Money)>> ComputeCompanyBalancesUntilAsync(
        long companyId, SolarDate untilDate, CancellationToken ct)
    {
        var raw = await _db.VoucherLines.AsNoTracking()
            .Join(_db.Vouchers.AsNoTracking(),
                l => l.VoucherId, v => v.Id,
                (l, v) => new { l.AccountId, Debit = l.Debit.Value, Credit = l.Credit.Value, v.CompanyId, v.State, v.DeletedAt, v.VoucherDate })
            .Where(x => x.CompanyId == companyId &&
                        x.DeletedAt == null &&
                        x.VoucherDate < untilDate &&
                        (x.State == VoucherState.Posted || x.State == VoucherState.Reconciled))
            .Select(x => new { x.AccountId, x.Debit, x.Credit })
            .ToListAsync(ct);

        return raw
            .GroupBy(x => x.AccountId)
            .Select(g => (g.Key, new Money((long)(g.Sum(x => x.Debit) - g.Sum(x => x.Credit)))))
            .ToList();
    }
}
