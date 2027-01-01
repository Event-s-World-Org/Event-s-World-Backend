namespace EventsWorld.Modules.Audit.Application;

/// <summary>Paginated result of <see cref="GetAuditLogsQuery"/>.</summary>
internal sealed record AuditLogPage(
    IReadOnlyList<AuditLogItemDto> Items,
    int Page,
    int PageSize,
    int Total);
