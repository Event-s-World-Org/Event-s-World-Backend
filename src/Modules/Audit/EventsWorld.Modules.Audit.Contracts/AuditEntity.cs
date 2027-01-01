namespace EventsWorld.Modules.Audit.Contracts;

/// <summary>
/// Describes the entity affected by an audited action.
/// <paramref name="Id"/> may be <see langword="null"/> when no entity exists (for example, a failed login for an unknown email).
/// </summary>
public sealed record AuditEntity(string Type, Guid? Id = null, Guid? EventId = null);
