using EventsWorld.Shared.Kernel.Domain;

namespace EventsWorld.Modules.Payments.Domain;

/// <summary>
/// One line of a transaction: a signed amount in an account. Positive amounts are money received,
/// negative ones say where it came from.
/// </summary>
internal sealed class LedgerEntry : Entity<Guid>
{
    private LedgerEntry() { }

    private LedgerEntry(Guid transactionId, Guid registrationId, Money amount)
        : base(Guid.CreateVersion7())
    {
        TransactionId = transactionId;
        RegistrationId = registrationId;
        Amount = amount;
    }

    public Guid TransactionId { get; private set; }

    /// <summary>Empty until the ledger records the transaction and finds or creates the account.</summary>
    public Guid AccountId { get; private set; }

    public Guid RegistrationId { get; private set; }

    public Money Amount { get; private set; } = null!;

    /// <summary>The account to find or create. Null when <see cref="AccountId"/> is already known.</summary>
    public LedgerAccountKey? PendingAccount { get; private set; }

    internal static LedgerEntry For(Guid transactionId, Guid registrationId, LedgerAccountKey account, Money amount) =>
        new(transactionId, registrationId, amount) { PendingAccount = account };

    /// <summary>The opposite amount in the same account.</summary>
    internal LedgerEntry Inverse(Guid transactionId) =>
        new(transactionId, RegistrationId, Money.Zero(Amount.Currency) - Amount) { AccountId = AccountId };

    internal void AssignAccount(Guid accountId)
    {
        AccountId = accountId;
        PendingAccount = null;
    }
}
