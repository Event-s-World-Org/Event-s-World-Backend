using EventsWorld.Modules.Audit.Domain;

namespace EventsWorld.Modules.Audit.Application;

/// <summary>Persistence port for staging and querying audit log records.</summary>
internal interface IAuditLogStore
{
    void Add(AuditLogEntry entry);

    Task<AuditLogPage> QueryAsync(GetAuditLogsQuery query, CancellationToken cancellationToken = default);
}
