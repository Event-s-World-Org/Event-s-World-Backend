using EventsWorld.Modules.Payments.Contracts;

namespace EventsWorld.Modules.Payments.Domain;

/// <summary>A row of the <c>payments.account_balances</c> view: the sum of an account's entries.</summary>
internal sealed class AccountBalance
{
    public Guid AccountId { get; private set; }

    public Guid EventId { get; private set; }

    public LedgerAccountType Type { get; private set; }

    public PaymentMethod? Method { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public decimal Balance { get; private set; }
}
