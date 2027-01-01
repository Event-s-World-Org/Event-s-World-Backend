namespace EventsWorld.Modules.Audit.Contracts;

/// <summary>
/// Identifies who performed an audited action. Use the factory methods rather than instantiating directly.
/// </summary>
public sealed record AuditActor
{
    private AuditActor(AuditActorType type, Guid? userId, Guid? registrationId)
    {
        Type = type;
        UserId = userId;
        RegistrationId = registrationId;
    }

    public AuditActorType Type { get; }

    public Guid? UserId { get; }

    public Guid? RegistrationId { get; }

    /// <summary>An automated or background system action with no user or participant.</summary>
    public static AuditActor System { get; } = new(AuditActorType.System, null, null);

    /// <summary>An action performed by a signed-in user account.</summary>
    public static AuditActor User(Guid userId)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        return new AuditActor(AuditActorType.User, userId, null);
    }

    /// <summary>An action performed by a participant authenticated with a personal-link token.</summary>
    public static AuditActor Participant(Guid registrationId)
    {
        if (registrationId == Guid.Empty)
        {
            throw new ArgumentException("Registration ID cannot be empty.", nameof(registrationId));
        }

        return new AuditActor(AuditActorType.Participant, null, registrationId);
    }
}
