namespace EventsWorld.Modules.Audit.Contracts;

/// <summary>Catalog of standardized audit action names (FR-06.4, database.md §3.6).</summary>
public static class AuditActions
{
    // Payments
    public const string PaymentApproved = "PAYMENT_APPROVED";
    public const string PaymentObserved = "PAYMENT_OBSERVED";
    public const string PaymentRejected = "PAYMENT_REJECTED";
    public const string PaymentReverted = "PAYMENT_REVERTED";
    public const string InPersonPaymentRecorded = "IN_PERSON_PAYMENT_RECORDED";

    // Registrations / Participants
    public const string ParticipantEdited = "PARTICIPANT_EDITED";

    // Events
    public const string EventPublished = "EVENT_PUBLISHED";
    public const string EventRegistrationsClosed = "EVENT_REGISTRATIONS_CLOSED";
    public const string EventRegistrationsReopened = "EVENT_REGISTRATIONS_REOPENED";
    public const string EventFinished = "EVENT_FINISHED";
    public const string EventSuspended = "EVENT_SUSPENDED";
    public const string EventReactivated = "EVENT_REACTIVATED";

    // Users / Auth
    public const string UserSuspended = "USER_SUSPENDED";
    public const string UserReactivated = "USER_REACTIVATED";
    public const string UserRoleChanged = "USER_ROLE_CHANGED";
    public const string LoginFailed = "LOGIN_FAILED";
}
