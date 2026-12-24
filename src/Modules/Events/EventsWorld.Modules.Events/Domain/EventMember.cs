using EventsWorld.Modules.Events.Contracts;

namespace EventsWorld.Modules.Events.Domain;

/// <summary>
/// A user's role in one event (<c>events.event_members</c>). The creator of an event is added as
/// <see cref="EventRole.Organizer"/>; every event-scoped authorization check reads this table.
/// </summary>
internal sealed class EventMember
{
    public Guid EventId { get; private set; }

    public Guid UserId { get; private set; }

    public EventRole Role { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    private EventMember()
    {
    }

    public static EventMember Create(Guid eventId, Guid userId, EventRole role, DateTimeOffset createdAt) =>
        new()
        {
            EventId = eventId,
            UserId = userId,
            Role = role,
            CreatedAt = createdAt,
        };
}
