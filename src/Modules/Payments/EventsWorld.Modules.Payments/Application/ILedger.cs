using EventsWorld.Modules.Payments.Domain;
using EventsWorld.Shared.Kernel.Domain;
using EventsWorld.Shared.Kernel.Results;

namespace EventsWorld.Modules.Payments.Application;

/// <summary>The accounting record of every event. It only grows: nothing in it is changed or deleted.</summary>
internal interface ILedger
{
    /// <summary>
    /// Adds a transaction to the unit of work, creating the event's accounts on first use. The use
    /// case then calls <c>IUnitOfWork.CommitAsync</c>, so the money, the status change, the audit
    /// record and the email are saved together or not at all.
    /// </summary>
    /// <returns>
    /// A conflict if the payment is already approved or the approval already reverted. When two
    /// requests race, the unique indexes make the second commit fail.
    /// </returns>
    Task<Result> RecordAsync(LedgerTransaction transaction, CancellationToken cancellationToken = default);

    /// <summary>The approval of a payment attempt with its entries, to revert it. Null if it was never approved.</summary>
    Task<LedgerTransaction?> FindApprovalAsync(Guid paymentSubmissionId, CancellationToken cancellationToken = default);

    Task<Money> GetEventBalanceAsync(Guid eventId, string currency, CancellationToken cancellationToken = default);

    Task<Money> GetRegistrationBalanceAsync(
        Guid registrationId,
        string currency,
        CancellationToken cancellationToken = default);
}
