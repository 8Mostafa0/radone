using Microsoft.EntityFrameworkCore;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.Domain.Entities;
using RadOne.Domain.Enums;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;
using RadOne.Infrastructure.Numbering;

namespace RadOne.Infrastructure.Services;

public sealed class VoucherService : IVoucherService
{
    private readonly Data.RadOneDbContext _db;
    private readonly Audit.IAuditWriter _audit;
    private readonly VoucherNumberAllocator _allocator;

    public VoucherService(Data.RadOneDbContext db, Audit.IAuditWriter audit, VoucherNumberAllocator allocator)
    {
        _db = db;
        _audit = audit;
        _allocator = allocator;
    }

    public async Task<VoucherDto> CreateAsync(CreateVoucherRequest request, CancellationToken ct = default)
    {
        if (request.Lines.Count == 0)
            throw new DomainException(ErrorCodes.VoucherHasNoLines, "سند باید حداقل یک ردیف داشته باشد.");

        var fy = await _db.FiscalYears.FirstAsync(f => f.Id == request.FiscalYearId, ct);
        if (fy.CompanyId != request.CompanyId)
            throw new DomainException(ErrorCodes.NotAuthorized, "سال مالی متعلق به شرکت دیگر است.");
        if (!fy.AllowsVoucherEntry)
            throw new DomainException(ErrorCodes.VoucherNotInActiveYear,
                $"ثبت سند در سال {fy.Label} مجاز نیست (وضعیت: {fy.Status}).");

        var date = ParseSolarDate(request.VoucherDate);
        if (!fy.Contains(date))
            throw new DomainException(ErrorCodes.VoucherDateOutOfRange,
                $"تاریخ سند باید بین {fy.StartDate} تا {fy.EndDate} باشد.");

        var rule = await _db.NumberingRules.FirstAsync(
            r => r.CompanyId == request.CompanyId && r.IsActive, ct);

        var draft = Voucher.CreateDraft(
            request.CompanyId, request.FiscalYearId, date, request.CreatedBy,
            request.Kind, request.Description, request.ReferenceVoucherId, request.Origin);

        foreach (var line in request.Lines)
        {
            draft.AddLine(
                line.AccountId,
                new Money((long)line.Debit),
                new Money((long)line.Credit),
                line.PartyId,
                line.Description);
        }

        draft.EnsureBalanced();

        var displayYear = date.Year;
        await _allocator.AllocateAndSaveAsync(draft, rule, displayYear, ct);

        await _audit.WriteAsync(
            "VOUCHER_CREATE", "Voucher", draft.Id,
            request.CreatedBy, null, request.CompanyId,
            after: new
            {
                draft.VoucherNoText,
                Kind = draft.Kind.ToString(),
                draft.TotalDebit,
                Lines = request.Lines.Count,
                Origin = draft.Origin
            });

        return await MapAsync(draft.Id, ct);
    }

    public async Task<VoucherDto?> GetAsync(long id, CancellationToken ct = default)
    {
        var exists = await _db.Vouchers.AnyAsync(v => v.Id == id && v.DeletedAt == null, ct);
        return exists ? await MapAsync(id, ct) : null;
    }

    public async Task<VoucherListResult> SearchAsync(VoucherFilter filter, CancellationToken ct = default)
    {
        var q = _db.Vouchers.AsNoTracking()
            .Where(v => v.CompanyId == filter.CompanyId && v.DeletedAt == null);

        if (filter.FiscalYearId is long fy)
            q = q.Where(v => v.FiscalYearId == fy);
        if (filter.State is var st && st is not null)
            q = q.Where(v => v.State == st);
        if (filter.Kind is var k && k is not null)
            q = q.Where(v => v.Kind == k);
        if (!string.IsNullOrWhiteSpace(filter.FromDate))
        {
            var from = ParseSolarDate(filter.FromDate);
            q = q.Where(v => v.VoucherDate >= from);
        }
        if (!string.IsNullOrWhiteSpace(filter.ToDate))
        {
            var to = ParseSolarDate(filter.ToDate);
            q = q.Where(v => v.VoucherDate <= to);
        }
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim();
            q = q.Where(v => v.VoucherNoText.Contains(s) ||
                             (v.Description != null && v.Description.Contains(s)));
        }

        var total = await q.CountAsync(ct);
        var items = await q
            .OrderByDescending(v => v.VoucherDate)
            .ThenByDescending(v => v.VoucherNo)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(v => v.Id)
            .ToListAsync(ct);

        var result = new List<VoucherDto>();
        foreach (var id in items)
            result.Add(await MapAsync(id, ct));

        return new VoucherListResult(result, total);
    }

    public async Task<VoucherDto> PostAsync(long id, long actorUserId, CancellationToken ct = default)
    {
        var v = await _db.Vouchers.Include("_lines").FirstAsync(x => x.Id == id, ct);
        v.Post(actorUserId);
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("VOUCHER_POST", "Voucher", id,
            actorUserId, null, v.CompanyId,
            after: new { v.VoucherNoText, State = v.State.ToString() });

        return await MapAsync(id, ct);
    }

    public async Task<VoucherDto> UnpostAsync(long id, long actorUserId, CancellationToken ct = default)
    {
        var v = await _db.Vouchers.FirstAsync(x => x.Id == id, ct);
        var before = v.State.ToString();
        v.Unpost(actorUserId);
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("VOUCHER_UNPOST", "Voucher", id,
            actorUserId, null, v.CompanyId,
            before: new { State = before }, after: new { State = v.State.ToString() });

        return await MapAsync(id, ct);
    }

    public async Task DeleteAsync(long id, CancellationToken ct = default)
    {
        var v = await _db.Vouchers.FirstAsync(x => x.Id == id, ct);
        v.Delete();
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync("VOUCHER_DELETE", "Voucher", id, null, null, v.CompanyId,
            before: new { v.VoucherNoText });
    }

    public async Task<IReadOnlyList<VoucherLinkDto>> LinksAsync(long voucherId, CancellationToken ct = default)
    {
        var links = await _db.VoucherLinks.AsNoTracking()
            .Where(l => l.SourceVoucherId == voucherId || l.TargetVoucherId == voucherId)
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync(ct);

        var result = new List<VoucherLinkDto>();
        foreach (var l in links)
        {
            var otherId = l.SourceVoucherId == voucherId ? l.TargetVoucherId : l.SourceVoucherId;
            var otherNo = await _db.Vouchers.AsNoTracking()
                .Where(v => v.Id == otherId)
                .Select(v => v.VoucherNoText)
                .FirstOrDefaultAsync(ct) ?? "?";

            result.Add(new VoucherLinkDto(
                l.Id, l.SourceVoucherId, l.TargetVoucherId, otherNo,
                l.LinkType, l.Note, l.CreatedAt));
        }
        return result;
    }

    private async Task<VoucherDto> MapAsync(long id, CancellationToken ct)
    {
        var v = await _db.Vouchers.AsNoTracking()
            .Include("_lines")
            .FirstAsync(x => x.Id == id, ct);

        var accountIds = v.Lines.Select(l => l.AccountId).Distinct().ToList();
        var accounts = await _db.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => new { a.Code, a.Name }, ct);

        var partyIds = v.Lines.Where(l => l.PartyId != null)
            .Select(l => l.PartyId!.Value).Distinct().ToList();
        var parties = partyIds.Count == 0
            ? new Dictionary<long, string>()
            : await _db.Parties.AsNoTracking()
                .Where(p => partyIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, p => p.Name, ct);

        var createdByName = await _db.Users.AsNoTracking()
            .Where(u => u.Id == v.CreatedBy)
            .Select(u => u.DisplayName)
            .FirstOrDefaultAsync(ct) ?? v.CreatedBy.ToString();

        string? postedByName = null;
        if (v.PostedBy is long pb)
            postedByName = await _db.Users.AsNoTracking()
                .Where(u => u.Id == pb)
                .Select(u => u.DisplayName)
                .FirstOrDefaultAsync(ct);

        var lines = v.Lines.OrderBy(l => l.LineNo).Select(l =>
        {
            accounts.TryGetValue(l.AccountId, out var acc);
            string? partyName = null;
            if (l.PartyId is long pid)
                parties.TryGetValue(pid, out partyName);

            return new VoucherLineDto(
                l.Id, l.LineNo, l.AccountId,
                acc?.Code ?? "?", acc?.Name ?? "?",
                l.PartyId, partyName,
                l.Debit.Value, l.Credit.Value, l.Description);
        }).ToList();

        return new VoucherDto(
            v.Id, v.CompanyId, v.FiscalYearId,
            v.VoucherNo, v.VoucherNoText,
            v.VoucherDate.ToString(), v.Kind, v.State, v.Description,
            v.TotalDebit.Value, v.TotalCredit.Value,
            v.ReferenceVoucherId, v.Origin,
            createdByName, postedByName, v.PostedAt, v.CreatedAt, lines);
    }

    internal static SolarDate ParseSolarDate(string s)
    {
        var parts = s.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3 ||
            !int.TryParse(parts[0], out var y) ||
            !int.TryParse(parts[1], out var m) ||
            !int.TryParse(parts[2], out var d))
            throw new DomainException(ErrorCodes.VoucherDateOutOfRange,
                "تاریخ باید به صورت 1405/08/12 باشد.");
        return new SolarDate(y, m, d);
    }
}
