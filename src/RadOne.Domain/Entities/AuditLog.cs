using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Domain.Entities;

public class AuditLog : Entity
{
    public DateTimeOffset OccurredAt { get; private set; } = DateTimeOffset.UtcNow;
    public long? ActorUserId { get; private set; }
    public string? ActorUsername { get; private set; }
    public long? CompanyId { get; private set; }
    public string EntityType { get; private set; } = string.Empty;
    public long? EntityId { get; private set; }
    public string EventCode { get; private set; } = string.Empty;
    public string? BeforeJson { get; private set; }
    public string? AfterJson { get; private set; }
    public string? CorrelationId { get; private set; }
    public string? DeviceInfo { get; private set; }

    private AuditLog() { }

    public static AuditLog Record(
        string eventCode,
        string entityType,
        long? entityId,
        long? actorUserId,
        string? actorUsername,
        long? companyId,
        string? beforeJson = null,
        string? afterJson = null,
        string? correlationId = null,
        string? deviceInfo = null)
    {
        if (string.IsNullOrWhiteSpace(eventCode))
            throw new DomainException(ErrorCodes.NotAuthorized, "کد رویداد لاگ الزامی است.");

        return new AuditLog
        {
            EventCode = eventCode,
            EntityType = entityType,
            EntityId = entityId,
            ActorUserId = actorUserId,
            ActorUsername = actorUsername,
            CompanyId = companyId,
            BeforeJson = beforeJson,
            AfterJson = afterJson,
            CorrelationId = correlationId,
            DeviceInfo = deviceInfo
        };
    }
}
