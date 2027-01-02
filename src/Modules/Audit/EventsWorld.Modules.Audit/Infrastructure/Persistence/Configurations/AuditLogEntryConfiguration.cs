using EventsWorld.Modules.Audit.Contracts;
using EventsWorld.Modules.Audit.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventsWorld.Modules.Audit.Infrastructure.Persistence.Configurations;

internal sealed class AuditLogEntryConfiguration : IEntityTypeConfiguration<AuditLogEntry>
{
    public void Configure(EntityTypeBuilder<AuditLogEntry> builder)
    {
        builder.ToTable("audit_log", table =>
        {
            table.HasCheckConstraint(
                "ck_audit_log_actor_type",
                "actor_type IN ('user', 'participant', 'system')");
            table.HasCheckConstraint(
                "ck_audit_log_actor_identity",
                "(actor_type = 'user' AND actor_user_id IS NOT NULL AND actor_registration_id IS NULL) OR "
                + "(actor_type = 'participant' AND actor_registration_id IS NOT NULL AND actor_user_id IS NULL) OR "
                + "(actor_type = 'system' AND actor_user_id IS NULL AND actor_registration_id IS NULL)");
            table.HasCheckConstraint(
                "ck_audit_log_action",
                "btrim(action) <> ''");
            table.HasCheckConstraint(
                "ck_audit_log_entity_type",
                "btrim(entity_type) <> ''");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.OccurredAt).IsRequired();

        builder.Property(e => e.ActorType)
            .HasConversion(type => ToDatabase(type), value => ToActorType(value))
            .IsRequired();

        builder.Property(e => e.ActorUserId);
        builder.Property(e => e.ActorRegistrationId);

        builder.Property(e => e.Action).IsRequired();
        builder.Property(e => e.EntityType).IsRequired();
        builder.Property(e => e.EntityId);
        builder.Property(e => e.EventId);

        builder.Property(e => e.Ip).HasColumnType("inet");
        builder.Property(e => e.Reason);
        builder.Property(e => e.Before).HasColumnType("jsonb");
        builder.Property(e => e.After).HasColumnType("jsonb");

        builder.HasIndex(e => new { e.EntityType, e.EntityId });
        builder.HasIndex(e => new { e.ActorUserId, e.OccurredAt });
        builder.HasIndex(e => new { e.Action, e.OccurredAt });
    }

    internal static string ToDatabase(AuditActorType type) => type switch
    {
        AuditActorType.User => "user",
        AuditActorType.Participant => "participant",
        AuditActorType.System => "system",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown audit actor type."),
    };

    internal static AuditActorType ToActorType(string value) => value switch
    {
        "user" => AuditActorType.User,
        "participant" => AuditActorType.Participant,
        "system" => AuditActorType.System,
        _ => throw new InvalidOperationException($"Unknown audit actor type '{value}'."),
    };
}
