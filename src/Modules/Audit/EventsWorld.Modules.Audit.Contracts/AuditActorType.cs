namespace EventsWorld.Modules.Audit.Contracts;

/// <summary>The type of actor responsible for an audited action (<c>audit.audit_log.actor_type</c>).</summary>
public enum AuditActorType
{
    User = 0,
    Participant = 1,
    System = 2,
}
