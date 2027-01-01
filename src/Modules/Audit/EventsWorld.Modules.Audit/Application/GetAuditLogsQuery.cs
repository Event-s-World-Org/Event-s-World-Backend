using EventsWorld.Modules.Audit.Contracts;
using EventsWorld.Shared.Kernel.CQRS;

namespace EventsWorld.Modules.Audit.Application;

/// <summary>
/// Filtered, paginated query over <c>audit.audit_log</c> prepared for US-035 (<c>GET /api/v1/admin/audit</c>).
/// </summary>
internal sealed record GetAuditLogsQuery(
    string? Action = null,
    string? EntityType = null,
    Guid? EntityId = null,
    AuditActorType? ActorType = null,
    Guid? ActorUserId = null,
    Guid? ActorRegistrationId = null,
    Guid? EventId = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    int Page = GetAuditLogsQuery.DefaultPage,
    int PageSize = GetAuditLogsQuery.DefaultPageSize) : IQuery<AuditLogPage>
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 100;
}
