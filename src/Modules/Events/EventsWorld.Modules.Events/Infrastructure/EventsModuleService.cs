using EventsWorld.Modules.Events.Contracts;
using EventsWorld.Modules.Events.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventsWorld.Modules.Events.Infrastructure;

/// <summary>Implements the Events module contract for other modules and the host.</summary>
internal sealed class EventsModuleService(EventsDbContext db) : IEventsModule
{
    public async Task<EventRole?> GetMemberRoleAsync(Guid eventId, Guid userId, CancellationToken cancellationToken = default)
    {
        var member = await db.EventMembers
            .AsNoTracking()
            .Where(m => m.EventId == eventId && m.UserId == userId)
            .Select(m => new { m.Role })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return member?.Role;
    }
}
