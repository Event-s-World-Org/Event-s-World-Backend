using EventsWorld.Modules.Audit.Contracts;

namespace EventsWorld.Modules.Audit.Application;

/// <summary>Read projection of an audit log entry returned by <see cref="GetAuditLogsQueryHandler"/>.</summary>
internal sealed record AuditLogItemDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    AuditActorType ActorType,
    Guid? ActorUserId,
    Guid? ActorRegistrationId,
    string Action,
    string EntityType,
    Guid? EntityId,
    Guid? EventId,
    string? Ip,
    string? Reason,
    string? Before,
    string? After);
