namespace EventsWorld.Modules.Events.Contracts;

/// <summary>What other modules and the host may ask the Events module.</summary>
public interface IEventsModule
{
    /// <summary>
    /// The user's role in the event (<c>events.event_members</c>), or null when the user is not a
    /// member or the event does not exist.
    /// </summary>
    Task<EventRole?> GetMemberRoleAsync(Guid eventId, Guid userId, CancellationToken cancellationToken = default);
}

/// <summary>
/// The role of a user in one event. A higher value includes the permissions of the lower ones:
/// an organizer can do everything a co-administrator can.
/// </summary>
public enum EventRole
{
    /// <summary>Co-administrator (<c>[Next]</c>).</summary>
    CoAdmin = 1,

    /// <summary>The creator of the event; the only role that sees the Event Balance.</summary>
    Organizer = 2,
}
