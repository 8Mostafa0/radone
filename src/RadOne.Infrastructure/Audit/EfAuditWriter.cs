using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RadOne.Domain.Entities;

namespace RadOne.Infrastructure.Audit;

public interface IAuditWriter
{
    Task WriteAsync(
        string eventCode,
        string entityType,
        long? entityId,
        long? actorUserId,
        string? actorUsername,
        long? companyId,
        object? before = null,
        object? after = null,
        string? correlationId = null,
        string? deviceInfo = null,
        CancellationToken ct = default);
}

public sealed class EfAuditWriter : IAuditWriter
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private readonly Data.RadOneDbContext _db;

    public EfAuditWriter(Data.RadOneDbContext db) => _db = db;

    public async Task WriteAsync(
        string eventCode,
        string entityType,
        long? entityId,
        long? actorUserId,
        string? actorUsername,
        long? companyId,
        object? before = null,
        object? after = null,
        string? correlationId = null,
        string? deviceInfo = null,
        CancellationToken ct = default)
    {
        var log = AuditLog.Record(
            eventCode, entityType, entityId,
            actorUserId, actorUsername, companyId,
            before is null ? null : JsonSerializer.Serialize(before, JsonOpts),
            after is null ? null : JsonSerializer.Serialize(after, JsonOpts),
            correlationId, deviceInfo);

        _db.AuditLogs.Add(log);
        await _db.SaveChangesAsync(ct);
    }
}
