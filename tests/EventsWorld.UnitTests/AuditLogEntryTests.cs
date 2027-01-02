using System.Net;
using EventsWorld.Modules.Audit.Contracts;
using EventsWorld.Modules.Audit.Domain;

namespace EventsWorld.UnitTests;

public sealed class AuditLogEntryTests
{
    [Fact]
    public void Create_WithUserActor_SetsExpectedFieldsAndUtcTimestamp()
    {
        var userId = Guid.CreateVersion7();
        var entityId = Guid.CreateVersion7();
        var eventId = Guid.CreateVersion7();
        var localTime = new DateTimeOffset(2027, 1, 1, 15, 30, 0, TimeSpan.FromHours(-4));
        var ip = IPAddress.Parse("190.10.20.30");

        var entry = AuditLogEntry.Create(
            occurredAt: localTime,
            actor: AuditActor.User(userId),
            action: $"  {AuditActions.PaymentApproved}  ",
            entity: new AuditEntity($"  {AuditEntityTypes.PaymentSubmission}  ", entityId, eventId),
            ip: ip,
            reason: "  Verified in bank  ",
            beforeJson: "{\"status\":\"pending\"}",
            afterJson: "{\"status\":\"approved\"}");

        Assert.NotEqual(Guid.Empty, entry.Id);
        Assert.Equal(7, entry.Id.Version);
        Assert.Equal(TimeSpan.Zero, entry.OccurredAt.Offset);
        Assert.Equal(localTime.ToUniversalTime(), entry.OccurredAt);
        Assert.Equal(AuditActorType.User, entry.ActorType);
        Assert.Equal(userId, entry.ActorUserId);
        Assert.Null(entry.ActorRegistrationId);
        Assert.Equal(AuditActions.PaymentApproved, entry.Action);
        Assert.Equal(AuditEntityTypes.PaymentSubmission, entry.EntityType);
        Assert.Equal(entityId, entry.EntityId);
        Assert.Equal(eventId, entry.EventId);
        Assert.Equal(ip, entry.Ip);
        Assert.Equal("Verified in bank", entry.Reason);
    }

    [Fact]
    public void Create_WithParticipantActor_SetsRegistrationIdAndLeavesUserIdNull()
    {
        var registrationId = Guid.CreateVersion7();

        var entry = AuditLogEntry.Create(
            DateTimeOffset.UtcNow,
            AuditActor.Participant(registrationId),
            AuditActions.ParticipantEdited,
            new AuditEntity(AuditEntityTypes.Registration, registrationId));

        Assert.Equal(AuditActorType.Participant, entry.ActorType);
        Assert.Null(entry.ActorUserId);
        Assert.Equal(registrationId, entry.ActorRegistrationId);
    }

    [Fact]
    public void Create_WithSystemActorAndNullEntityId_AllowsLoginFailedForUnknownEmail()
    {
        var entry = AuditLogEntry.Create(
            DateTimeOffset.UtcNow,
            AuditActor.System,
            AuditActions.LoginFailed,
            new AuditEntity(AuditEntityTypes.Account),
            reason: "   ");

        Assert.Equal(AuditActorType.System, entry.ActorType);
        Assert.Null(entry.ActorUserId);
        Assert.Null(entry.ActorRegistrationId);
        Assert.Null(entry.EntityId);
        Assert.Null(entry.Reason);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankAction_Throws(string action)
    {
        Assert.Throws<ArgumentException>(() =>
            AuditLogEntry.Create(
                DateTimeOffset.UtcNow,
                AuditActor.System,
                action,
                new AuditEntity(AuditEntityTypes.Event, Guid.CreateVersion7())));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankEntityType_Throws(string entityType)
    {
        Assert.Throws<ArgumentException>(() =>
            AuditLogEntry.Create(
                DateTimeOffset.UtcNow,
                AuditActor.System,
                AuditActions.EventPublished,
                new AuditEntity(entityType, Guid.CreateVersion7())));
    }

    [Fact]
    public void AuditActor_WithEmptyGuid_Throws()
    {
        Assert.Throws<ArgumentException>(() => AuditActor.User(Guid.Empty));
        Assert.Throws<ArgumentException>(() => AuditActor.Participant(Guid.Empty));
    }
}
