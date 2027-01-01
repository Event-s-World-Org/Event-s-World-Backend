using EventsWorld.Shared.Kernel.Results;

namespace EventsWorld.Modules.Payments.Domain;

internal static class LedgerErrors
{
    public static readonly Error AmountNotPositive = Error.Validation(
        "payments.amount_not_positive",
        "The amount of a payment must be greater than zero.");

    public static readonly Error ReversalReasonRequired = Error.Validation(
        "payments.reversal_reason_required",
        "A reason is required to revert an approved payment.");

    public static readonly Error NotReversible = Error.Conflict(
        "payments.not_reversible",
        "Only an approved payment can be reverted.");

    public static readonly Error AlreadyApproved = Error.Conflict(
        "payments.already_approved",
        "This payment has already been approved.");

    public static readonly Error AlreadyReversed = Error.Conflict(
        "payments.already_reversed",
        "This approval has already been reverted.");
}
