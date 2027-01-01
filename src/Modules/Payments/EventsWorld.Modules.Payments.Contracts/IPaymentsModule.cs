using EventsWorld.Shared.Kernel.Domain;

namespace EventsWorld.Modules.Payments.Contracts;

/// <summary>
/// What other modules can ask the Payments module. Balances are always computed from the ledger
/// entries, never stored. Neither method checks who is asking: the caller authorizes the user first.
/// </summary>
public interface IPaymentsModule
{
    /// <summary>
    /// The money the organizer has really received for the event: approved payments minus reversals,
    /// by QR and in cash.
    /// </summary>
    /// <param name="eventId">The event.</param>
    /// <param name="currency">The event's currency, so an event without payments gets a zero in it.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<Money> GetEventBalanceAsync(Guid eventId, string currency, CancellationToken cancellationToken = default);

    /// <summary>The money received for one registration: its approved payments minus their reversals.</summary>
    /// <param name="registrationId">The registration.</param>
    /// <param name="currency">The event's currency.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<Money> GetRegistrationBalanceAsync(
        Guid registrationId,
        string currency,
        CancellationToken cancellationToken = default);
}
