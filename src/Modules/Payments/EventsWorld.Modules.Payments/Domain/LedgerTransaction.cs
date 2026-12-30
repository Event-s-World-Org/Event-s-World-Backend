using EventsWorld.Shared.Kernel.Domain;
using EventsWorld.Shared.Kernel.Results;

namespace EventsWorld.Modules.Payments.Domain;

/// <summary>
/// A movement of money that has already happened: entries that sum to zero. It is never changed or
/// deleted; a mistake is corrected with a <see cref="Reversal"/>. PostgreSQL enforces the same rules.
/// </summary>
internal sealed class LedgerTransaction : AggregateRoot<Guid>
{
    private readonly List<LedgerEntry> _entries = [];

    private LedgerTransaction() { }

    private LedgerTransaction(
        LedgerTransactionType type,
        Guid eventId,
        Guid registrationId,
        Guid? paymentSubmissionId,
        Guid actorUserId,
        DateTimeOffset occurredAt)
        : base(Guid.CreateVersion7())
    {
        Type = type;
        EventId = eventId;
        RegistrationId = registrationId;
        PaymentSubmissionId = paymentSubmissionId;
        ActorUserId = actorUserId;
        OccurredAt = occurredAt;
    }

    public LedgerTransactionType Type { get; private set; }

    public Guid EventId { get; private set; }

    public Guid RegistrationId { get; private set; }

    public Guid? PaymentSubmissionId { get; private set; }

    /// <summary>The transaction this one corrects. Only for reversals.</summary>
    public Guid? ReversedTransactionId { get; private set; }

    public string? Reason { get; private set; }

    /// <summary>Who approved, collected or reverted the payment.</summary>
    public Guid ActorUserId { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    /// <summary>
    /// How many entries it was recorded with. The database compares it with the real number, so
    /// nobody can add entries to a transaction later.
    /// </summary>
    public int EntryCount { get; private set; }

    public IReadOnlyCollection<LedgerEntry> Entries => _entries.AsReadOnly();

    /// <summary>The organizer's cash goes up by the amount, and it comes from registration revenue.</summary>
    public static Result<LedgerTransaction> PaymentApproved(
        ApprovedPayment payment,
        Guid actorUserId,
        DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(payment);

        if (payment.Amount.Amount <= 0)
        {
            return LedgerErrors.AmountNotPositive;
        }

        var transaction = new LedgerTransaction(
            LedgerTransactionType.PaymentApproved,
            payment.EventId,
            payment.RegistrationId,
            payment.PaymentSubmissionId,
            actorUserId,
            occurredAt);

        var currency = payment.Amount.Currency;
        transaction.Add(LedgerEntry.For(
            transaction.Id,
            payment.RegistrationId,
            LedgerAccountKey.OrganizerCash(payment.EventId, payment.Method, currency),
            payment.Amount));
        transaction.Add(LedgerEntry.For(
            transaction.Id,
            payment.RegistrationId,
            LedgerAccountKey.RegistrationRevenue(payment.EventId, currency),
            Money.Zero(currency) - payment.Amount));

        return transaction;
    }

    /// <summary>
    /// Corrects an approval made by mistake with the opposite entries in the same accounts.
    /// <paramref name="original"/> must come from the ledger, with its entries.
    /// </summary>
    public static Result<LedgerTransaction> Reversal(
        LedgerTransaction original,
        string? reason,
        Guid actorUserId,
        DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(original);

        if (original.Type != LedgerTransactionType.PaymentApproved)
        {
            return LedgerErrors.NotReversible;
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return LedgerErrors.ReversalReasonRequired;
        }

        if (original._entries.Count == 0 || original._entries.Any(entry => entry.PendingAccount is not null))
        {
            throw new ArgumentException("The original transaction must be recorded and loaded with its entries.", nameof(original));
        }

        var reversal = new LedgerTransaction(
            LedgerTransactionType.Reversal,
            original.EventId,
            original.RegistrationId,
            original.PaymentSubmissionId,
            actorUserId,
            occurredAt)
        {
            ReversedTransactionId = original.Id,
            Reason = reason.Trim(),
        };

        foreach (var entry in original._entries)
        {
            reversal.Add(entry.Inverse(reversal.Id));
        }

        return reversal;
    }

    private void Add(LedgerEntry entry)
    {
        _entries.Add(entry);
        EntryCount = _entries.Count;
    }
}
