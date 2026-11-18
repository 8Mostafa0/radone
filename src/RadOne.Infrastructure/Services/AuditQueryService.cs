using Microsoft.EntityFrameworkCore;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;

namespace RadOne.Infrastructure.Services;

public sealed class AuditQueryService : IAuditQueryService
{
    private readonly Data.RadOneDbContext _db;

    public AuditQueryService(Data.RadOneDbContext db) => _db = db;

    public async Task<AuditListResult> SearchAsync(AuditFilter filter, CancellationToken ct = default)
    {
        var q = _db.AuditLogs.AsNoTracking();

        if (filter.CompanyId is long cid)
            q = q.Where(a => a.CompanyId == cid || a.CompanyId == null);
        if (!string.IsNullOrWhiteSpace(filter.EventCode))
            q = q.Where(a => a.EventCode.Contains(filter.EventCode));
        if (!string.IsNullOrWhiteSpace(filter.ActorSearch))
            q = q.Where(a => a.ActorUsername != null && a.ActorUsername.Contains(filter.ActorSearch));

        var total = await q.CountAsync(ct);

        var items = await q
            .OrderByDescending(a => a.OccurredAt)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(ct);

        var userIds = items.Where(i => i.ActorUserId != null)
            .Select(i => i.ActorUserId!.Value).Distinct().ToList();
        var users = userIds.Count == 0
            ? new Dictionary<long, string>()
            : await _db.Users.AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        var dtos = items.Select(a =>
        {
            string? name = null;
            if (a.ActorUserId is long uid)
                users.TryGetValue(uid, out name);
            name ??= a.ActorUsername;

            return new AuditLogDto(
                a.Id,
                ToSolar(a.OccurredAt.ToLocalTime().LocalDateTime),
                name,
                a.EventCode,
                a.EntityType,
                a.EntityId,
                a.CompanyId,
                a.BeforeJson,
                a.AfterJson);
        }).ToList();

        return new AuditListResult(dtos, total);
    }

    private static string ToSolar(DateTime dt)
    {
        var s = Domain.Primitives.SolarDate.FromGregorian(dt);
        var y = s.Year.ToString("0000");
        var m = s.Month.ToString("00");
        var d = s.Day.ToString("00");
        return $"{y}/{m}/{d} {dt:HH:mm:ss}";
    }
}
