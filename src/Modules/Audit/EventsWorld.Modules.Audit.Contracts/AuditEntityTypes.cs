namespace EventsWorld.Modules.Audit.Contracts;

/// <summary>Catalog of standardized entity type names recorded in <c>audit.audit_log.entity_type</c>.</summary>
public static class AuditEntityTypes
{
    public const string Account = "account";
    public const string Event = "event";
    public const string Registration = "registration";
    public const string PaymentSubmission = "payment_submission";
    public const string LedgerTransaction = "ledger_transaction";
    public const string StoredFile = "stored_file";
}
