using EventsWorld.Modules.Audit.Contracts;
using EventsWorld.Modules.Audit.Domain;

namespace EventsWorld.Modules.Audit.Application;

/// <summary>
/// Implements <see cref="IAuditLog"/> by sanitizing <c>before</c>/<c>after</c> snapshots, capturing
/// the actor and client IP, and staging the entry inside the active unit of work.
/// </summary>
internal sealed class AuditLogService(
    IAuditLogStore store,
    IAuditContextAccessor contextAccessor,
    TimeProvider timeProvider) : IAuditLog
{
    public void Record(
        string action,
        AuditEntity entity,
        object? before = null,
        object? after = null,
        string? reason = null,
        AuditActor? actor = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentNullException.ThrowIfNull(entity);

        var context = contextAccessor.GetCurrentContext();
        var effectiveActor = actor ?? context.Actor;

        var entry = AuditLogEntry.Create(
            occurredAt: timeProvider.GetUtcNow(),
            actor: effectiveActor,
            action: action,
            entity: entity,
            ip: context.ClientIp,
            reason: reason,
            beforeJson: AuditPayloadSanitizer.SanitizeToJson(before),
            afterJson: AuditPayloadSanitizer.SanitizeToJson(after));

        store.Add(entry);
    }
}
