using EventsWorld.Modules.Events.Contracts;
using EventsWorld.Modules.Events.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventsWorld.Modules.Events.Infrastructure.Persistence.Configurations;

internal sealed class EventMemberConfiguration : IEntityTypeConfiguration<EventMember>
{
    public void Configure(EntityTypeBuilder<EventMember> builder)
    {
        builder.ToTable("event_members", table =>
            table.HasCheckConstraint("ck_event_members_role", "role IN ('organizer', 'co_admin')"));

        builder.HasKey(m => new { m.EventId, m.UserId });

        builder.Property(m => m.Role)
            .HasConversion(role => ToDatabase(role), value => ToEventRole(value))
            .IsRequired();

        builder.Property(m => m.CreatedAt).HasDefaultValueSql("now()");

        // "My events" lists the events of a user.
        builder.HasIndex(m => m.UserId);
    }

    internal static string ToDatabase(EventRole role) => role switch
    {
        EventRole.Organizer => "organizer",
        EventRole.CoAdmin => "co_admin",
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown event role."),
    };

    internal static EventRole ToEventRole(string value) => value switch
    {
        "organizer" => EventRole.Organizer,
        "co_admin" => EventRole.CoAdmin,
        _ => throw new InvalidOperationException($"Unknown event role '{value}'."),
    };
}
