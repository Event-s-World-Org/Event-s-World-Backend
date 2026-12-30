using EventsWorld.Modules.Payments.Contracts;
using EventsWorld.Shared.Kernel.Domain;

namespace EventsWorld.Modules.Payments.Domain;

/// <summary>
/// An account of an event. It has no balance: balances are the sum of its entries.
/// Accounts are created by the ledger the first time they are used.
/// </summary>
internal sealed class LedgerAccount : Entity<Guid>
{
    private LedgerAccount() { }

    public Guid EventId { get; private set; }

    public LedgerAccountType Type { get; private set; }

    public PaymentMethod? Method { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public bool Matches(LedgerAccountKey key) =>
        EventId == key.EventId && Type == key.Type && Method == key.Method && Currency == key.Currency;
}
