using System.Net;
using EventsWorld.Modules.Audit.Contracts;
using EventsWorld.Shared.Kernel.Domain;

namespace EventsWorld.Modules.Audit.Domain;

/// <summary>
/// Immutable audit record stored in <c>audit.audit_log</c> (database.md §3.6, FR-06.4, NFR-04.5).
/// Records who performed a sensitive action, when, from which IP, on which entity, and the sanitized
/// before/after snapshots. Once created, rows are append-only in PostgreSQL.
/// </summary>
internal sealed class AuditLogEntry : Entity<Guid>
{
    private AuditLogEntry() { }

    private AuditLogEntry(
        Guid id,
        DateTimeOffset occurredAt,
        AuditActorType actorType,
        Guid? actorUserId,
        Guid? actorRegistrationId,
        string action,
        string entityType,
        Guid? entityId,
        Guid? eventId,
        IPAddress? ip,
        string? reason,
        string? before,
        string? after)
        : base(id)
    {
        OccurredAt = occurredAt;
        ActorType = actorType;
        ActorUserId = actorUserId;
        ActorRegistrationId = actorRegistrationId;
        Action = action;
        EntityType = entityType;
        EntityId = entityId;
        EventId = eventId;
        Ip = ip;
        Reason = reason;
        Before = before;
        After = after;
    }

    public DateTimeOffset OccurredAt { get; private set; }

    public AuditActorType ActorType { get; private set; }

    public Guid? ActorUserId { get; private set; }

    public Guid? ActorRegistrationId { get; private set; }

    public string Action { get; private set; } = string.Empty;

    public string EntityType { get; private set; } = string.Empty;

    public Guid? EntityId { get; private set; }

    public Guid? EventId { get; private set; }

    public IPAddress? Ip { get; private set; }

    public string? Reason { get; private set; }

    public string? Before { get; private set; }

    public string? After { get; private set; }

    public static AuditLogEntry Create(
        DateTimeOffset occurredAt,
        AuditActor actor,
        string action,
        AuditEntity entity,
        IPAddress? ip = null,
        string? reason = null,
        string? beforeJson = null,
        string? afterJson = null)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentException.ThrowIfNullOrWhiteSpace(entity.Type);

        ValidateActor(actor);

        return new AuditLogEntry(
            Guid.CreateVersion7(),
            occurredAt.ToUniversalTime(),
            actor.Type,
            actor.UserId,
            actor.RegistrationId,
            action.Trim(),
            entity.Type.Trim(),
            entity.Id,
            entity.EventId,
            ip,
            string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            beforeJson,
            afterJson);
    }

    private static void ValidateActor(AuditActor actor)
    {
        switch (actor.Type)
        {
            case AuditActorType.User:
                if (actor.UserId is null || actor.UserId == Guid.Empty || actor.RegistrationId is not null)
                {
                    throw new ArgumentException(
                        "A user actor must have a non-empty UserId and a null RegistrationId.",
                        nameof(actor));
                }

                break;

            case AuditActorType.Participant:
                if (actor.RegistrationId is null || actor.RegistrationId == Guid.Empty || actor.UserId is not null)
                {
                    throw new ArgumentException(
                        "A participant actor must have a non-empty RegistrationId and a null UserId.",
                        nameof(actor));
                }

                break;

            case AuditActorType.System:
                if (actor.UserId is not null || actor.RegistrationId is not null)
                {
                    throw new ArgumentException(
                        "A system actor cannot have a UserId or RegistrationId.",
                        nameof(actor));
                }

                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(actor), actor.Type, "Unknown audit actor type.");
        }
    }
}
