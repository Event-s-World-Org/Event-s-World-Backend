namespace EventsWorld.Modules.Audit.Contracts;

/// <summary>
/// Public contract of the Audit module (ADR-0003, database.md §3.6, FR-06.4, NFR-04.5).
/// Stages an append-only audit entry into <c>audit.audit_log</c> within the caller's unit of work;
/// the entry is persisted only when <c>IUnitOfWork.CommitAsync</c> succeeds.
/// </summary>
public interface IAuditLog
{
    /// <summary>
    /// Stages an audit record for a sensitive action within the active unit of work.
    /// When <paramref name="actor"/> is <see langword="null"/>, it is resolved from the current HTTP context
    /// (authenticated user, participant token, or <see cref="AuditActor.System"/>).
    /// </summary>
    void Record(
        string action,
        AuditEntity entity,
        object? before = null,
        object? after = null,
        string? reason = null,
        AuditActor? actor = null);
}
