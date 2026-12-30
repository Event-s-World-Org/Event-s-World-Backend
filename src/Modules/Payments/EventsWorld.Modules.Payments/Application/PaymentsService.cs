using EventsWorld.Modules.Payments.Contracts;
using EventsWorld.Shared.Kernel.Domain;

namespace EventsWorld.Modules.Payments.Application;

internal sealed class PaymentsService(ILedger ledger) : IPaymentsModule
{
    public Task<Money> GetEventBalanceAsync(
        Guid eventId,
        string currency,
        CancellationToken cancellationToken = default) =>
        ledger.GetEventBalanceAsync(eventId, currency, cancellationToken);

    public Task<Money> GetRegistrationBalanceAsync(
        Guid registrationId,
        string currency,
        CancellationToken cancellationToken = default) =>
        ledger.GetRegistrationBalanceAsync(registrationId, currency, cancellationToken);
}
