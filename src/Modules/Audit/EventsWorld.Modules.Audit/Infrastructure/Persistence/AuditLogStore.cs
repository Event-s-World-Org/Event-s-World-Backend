using EventsWorld.Modules.Audit.Application;
using EventsWorld.Modules.Audit.Domain;
using EventsWorld.Shared.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventsWorld.Modules.Audit.Infrastructure.Persistence;

internal sealed class AuditLogStore(AuditDbContext dbContext, IUnitOfWork unitOfWork) : IAuditLogStore
{
    public void Add(AuditLogEntry entry)
    {
        dbContext.AuditLogs.Add(entry);
        unitOfWork.Enlist(dbContext);
    }

    public async Task<AuditLogPage> QueryAsync(
        GetAuditLogsQuery query,
        CancellationToken cancellationToken = default)
    {
        var filter = dbContext.AuditLogs.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            var action = query.Action.Trim();
            filter = filter.Where(e => e.Action == action);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            var entityType = query.EntityType.Trim();
            filter = filter.Where(e => e.EntityType == entityType);
        }

        if (query.EntityId is { } entityId)
        {
            filter = filter.Where(e => e.EntityId == entityId);
        }

        if (query.ActorType is { } actorType)
        {
            filter = filter.Where(e => e.ActorType == actorType);
        }

        if (query.ActorUserId is { } actorUserId)
        {
            filter = filter.Where(e => e.ActorUserId == actorUserId);
        }

        if (query.ActorRegistrationId is { } actorRegistrationId)
        {
            filter = filter.Where(e => e.ActorRegistrationId == actorRegistrationId);
        }

        if (query.EventId is { } eventId)
        {
            filter = filter.Where(e => e.EventId == eventId);
        }

        if (query.From is { } from)
        {
            var fromUtc = from.ToUniversalTime();
            filter = filter.Where(e => e.OccurredAt >= fromUtc);
        }

        if (query.To is { } to)
        {
            var toUtc = to.ToUniversalTime();
            filter = filter.Where(e => e.OccurredAt <= toUtc);
        }

        var total = await filter.CountAsync(cancellationToken).ConfigureAwait(false);

        var rows = await filter
            .OrderByDescending(e => e.OccurredAt)
            .ThenByDescending(e => e.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var items = rows
            .Select(e => new AuditLogItemDto(
                e.Id,
                e.OccurredAt,
                e.ActorType,
                e.ActorUserId,
                e.ActorRegistrationId,
                e.Action,
                e.EntityType,
                e.EntityId,
                e.EventId,
                e.Ip?.ToString(),
                e.Reason,
                e.Before,
                e.After))
            .ToList();

        return new AuditLogPage(items, query.Page, query.PageSize, total);
    }
}
