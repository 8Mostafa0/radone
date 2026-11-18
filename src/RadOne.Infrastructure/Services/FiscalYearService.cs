using Microsoft.EntityFrameworkCore;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.Domain.Entities;
using RadOne.Domain.Enums;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;
using RadOne.Domain.Services;

namespace RadOne.Infrastructure.Services;

public sealed class FiscalYearService : IFiscalYearService
{
    private readonly Data.RadOneDbContext _db;
    private readonly Audit.IAuditWriter _audit;

    // آخرین نشست بازگشایی (در حافظه اپ — M3 ساده)
    private ReopenSession? _activeReopen;

    public FiscalYearService(Data.RadOneDbContext db, Audit.IAuditWriter audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<IReadOnlyList<FiscalYearDto>> ListAsync(long companyId, CancellationToken ct = default)
    {
        var list = await _db.FiscalYears.AsNoTracking()
            .Where(f => f.CompanyId == companyId)
            .OrderByDescending(f => f.Label)
            .ToListAsync(ct);
        return list.Select(Map).ToList();
    }

    public async Task<FiscalYearDto?> GetActiveAsync(long companyId, CancellationToken ct = default)
    {
        var fy = await _db.FiscalYears.AsNoTracking()
            .FirstOrDefaultAsync(f => f.CompanyId == companyId && f.Status == FiscalYearStatus.Active, ct);
        return fy is null ? null : Map(fy);
    }

    public async Task<FiscalYearDto> CreateAsync(CreateFiscalYearRequest request, CancellationToken ct = default)
    {
        var start = new SolarDate(request.StartYear, request.StartMonth, request.StartDay);
        var end = new SolarDate(request.EndYear, request.EndMonth, request.EndDay);
        var fy = FiscalYear.Create(request.CompanyId, request.Label, start, end);

        _db.FiscalYears.Add(fy);
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync(
            "FY_CREATE", "FiscalYear", fy.Id, null, "system", request.CompanyId,
            after: new { fy.Label, Start = start.ToString(), End = end.ToString() });

        return Map(fy);
    }

    public async Task ActivateAsync(long fiscalYearId, long actorUserId, CancellationToken ct = default)
    {
        var fy = await _db.FiscalYears.FirstAsync(f => f.Id == fiscalYearId, ct);
        var another = await _db.FiscalYears.AnyAsync(
            f => f.CompanyId == fy.CompanyId &&
                 f.Status == FiscalYearStatus.Active &&
                 f.Id != fy.Id, ct);

        fy.Activate(actorUserId, another);
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("FY_ACTIVATE", "FiscalYear", fy.Id, actorUserId, null, fy.CompanyId,
            after: new { Status = fy.Status.ToString() });
    }

    public async Task CloseAsync(long fiscalYearId, long actorUserId, string? reason, CancellationToken ct = default)
    {
        var fy = await _db.FiscalYears.FirstAsync(f => f.Id == fiscalYearId, ct);
        var before = fy.Status.ToString();
        fy.Close(actorUserId, reason);
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("FY_CLOSE", "FiscalYear", fy.Id, actorUserId, null, fy.CompanyId,
            before: new { Status = before }, after: new { Status = fy.Status.ToString(), Reason = reason });
    }

    public async Task<IReadOnlyList<FiscalYearEventDto>> HistoryAsync(long fiscalYearId, CancellationToken ct = default)
    {
        var events = await _db.FiscalYearEvents.AsNoTracking()
            .Where(e => e.FiscalYearId == fiscalYearId)
            .OrderByDescending(e => e.OccurredAt)
            .ToListAsync(ct);

        var userIds = events.Select(e => e.ActorUserId).Distinct().ToList();
        var users = await _db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        return events.Select(e => new FiscalYearEventDto(
            e.FromStatus.ToString(),
            e.ToStatus.ToString(),
            users.TryGetValue(e.ActorUserId, out var name) ? name : e.ActorUserId.ToString(),
            e.Reason,
            e.OccurredAt)).ToList();
    }

    public async Task<ReopenResultDto> BeginReopenAsync(long fiscalYearId, long actorUserId, string reason, CancellationToken ct = default)
    {
        var target = await _db.FiscalYears.FirstAsync(f => f.Id == fiscalYearId, ct);
        var currentActive = await _db.FiscalYears.FirstAsync(
            f => f.CompanyId == target.CompanyId && f.Status == FiscalYearStatus.Active, ct);

        var session = FiscalYearWorkflow.BeginReopen(currentActive, target, actorUserId, reason);
        await _db.SaveChangesAsync(ct);

        _activeReopen = session;

        await _audit.WriteAsync("FY_TEMP_CLOSE", "FiscalYear", currentActive.Id, actorUserId, null, currentActive.CompanyId,
            after: new { Status = currentActive.Status.ToString() });
        await _audit.WriteAsync("FY_REOPEN", "FiscalYear", target.Id, actorUserId, null, target.CompanyId,
            after: new { Status = target.Status.ToString(), Reason = reason });

        return new ReopenResultDto(
            session.TempClosedFiscalYearId,
            session.ReopenedFiscalYearId,
            new[]
            {
                "سال فعال فعلی موقتاً بسته شد",
                "سال قبلی بازگشایی شد",
                "اصلاحات را انجام دهید",
                "سال قبلی دوباره بسته می‌شود",
                "سال فعلی دوباره فعال می‌شود"
            });
    }

    public async Task EndReopenAsync(long actorUserId, CancellationToken ct = default)
    {
        if (_activeReopen is null)
            throw new DomainException(ErrorCodes.InvalidTransition, "نشست بازگشایی فعال نیست.");

        var previouslyActive = await _db.FiscalYears.FirstAsync(
            f => f.Id == _activeReopen.TempClosedFiscalYearId, ct);
        var reopened = await _db.FiscalYears.FirstAsync(
            f => f.Id == _activeReopen.ReopenedFiscalYearId, ct);

        FiscalYearWorkflow.EndReopen(previouslyActive, reopened, actorUserId);
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("FY_CLOSE", "FiscalYear", reopened.Id, actorUserId, null, reopened.CompanyId,
            after: new { Status = reopened.Status.ToString(), Note = "پایان بازگشایی" });
        await _audit.WriteAsync("FY_ACTIVATE", "FiscalYear", previouslyActive.Id, actorUserId, null, previouslyActive.CompanyId,
            after: new { Status = previouslyActive.Status.ToString() });

        _activeReopen = null;
    }

    private static FiscalYearDto Map(FiscalYear f) => new(
        f.Id, f.CompanyId, f.Label,
        f.StartDate.ToString(), f.EndDate.ToString(),
        f.Status, f.AllowsVoucherEntry);
}
