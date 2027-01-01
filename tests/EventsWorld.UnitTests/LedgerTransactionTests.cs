using EventsWorld.Modules.Payments.Contracts;
using EventsWorld.Modules.Payments.Domain;
using EventsWorld.Shared.Kernel.Domain;

namespace EventsWorld.UnitTests;

public sealed class LedgerTransactionTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 15, 14, 30, 0, TimeSpan.Zero);
    private static readonly Guid Actor = Guid.CreateVersion7();

    [Theory]
    [InlineData(PaymentMethod.Qr)]
    [InlineData(PaymentMethod.Cash)]
    internal void PaymentApproved_MovesTheAmountFromRevenueToTheOrganizersCash(PaymentMethod method)
    {
        var payment = Payment(120m, method);

        var transaction = LedgerTransaction.PaymentApproved(payment, Actor, Now).Value;

        Assert.Equal(LedgerTransactionType.PaymentApproved, transaction.Type);
        Assert.Equal(payment.EventId, transaction.EventId);
        Assert.Equal(payment.RegistrationId, transaction.RegistrationId);
        Assert.Equal(payment.PaymentSubmissionId, transaction.PaymentSubmissionId);
        Assert.Equal(Actor, transaction.ActorUserId);
        Assert.Equal(Now, transaction.OccurredAt);
        Assert.Null(transaction.ReversedTransactionId);
        Assert.Null(transaction.Reason);
        Assert.Equal(2, transaction.EntryCount);
        Assert.Collection(
            transaction.Entries,
            cash =>
            {
                Assert.Equal(LedgerAccountKey.OrganizerCash(payment.EventId, method, "BOB"), cash.PendingAccount);
                Assert.Equal(new Money(120.00m, "BOB"), cash.Amount);
                Assert.Equal(payment.RegistrationId, cash.RegistrationId);
            },
            revenue =>
            {
                Assert.Equal(LedgerAccountKey.RegistrationRevenue(payment.EventId, "BOB"), revenue.PendingAccount);
                Assert.Equal(new Money(-120.00m, "BOB"), revenue.Amount);
                Assert.Equal(payment.RegistrationId, revenue.RegistrationId);
            });
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-0.01")]
    public void PaymentApproved_WithoutAPositiveAmount_Fails(string amount)
    {
        var payment = Payment(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture));

        var result = LedgerTransaction.PaymentApproved(payment, Actor, Now);

        Assert.Equal(LedgerErrors.AmountNotPositive, result.Error);
    }

    [Fact]
    public void Reversal_HasTheOppositeAmountsInTheSameAccounts_AndPointsToTheOriginal()
    {
        var original = Recorded(Payment(85.50m));

        var reversal = LedgerTransaction.Reversal(original, "  Comprobante equivocado ", Actor, Now.AddHours(1)).Value;

        Assert.Equal(LedgerTransactionType.Reversal, reversal.Type);
        Assert.Equal(original.Id, reversal.ReversedTransactionId);
        Assert.Equal(original.EventId, reversal.EventId);
        Assert.Equal(original.RegistrationId, reversal.RegistrationId);
        Assert.Equal(original.PaymentSubmissionId, reversal.PaymentSubmissionId);
        Assert.Equal("Comprobante equivocado", reversal.Reason);
        Assert.Equal(Now.AddHours(1), reversal.OccurredAt);
        Assert.NotEqual(original.Id, reversal.Id);
        Assert.Equal([-85.50m, 85.50m], reversal.Entries.Select(e => e.Amount.Amount));
        Assert.Equal(original.Entries.Select(e => e.AccountId), reversal.Entries.Select(e => e.AccountId));
        Assert.All(reversal.Entries, entry => Assert.Equal(reversal.Id, entry.TransactionId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Reversal_WithoutAReason_Fails(string? reason)
    {
        var result = LedgerTransaction.Reversal(Recorded(Payment(50m)), reason, Actor, Now);

        Assert.Equal(LedgerErrors.ReversalReasonRequired, result.Error);
    }

    [Fact]
    public void Reversal_OfAReversal_Fails()
    {
        var reversal = LedgerTransaction.Reversal(Recorded(Payment(50m)), "Error", Actor, Now).Value;

        var result = LedgerTransaction.Reversal(reversal, "Otra vez", Actor, Now);

        Assert.Equal(LedgerErrors.NotReversible, result.Error);
    }

    [Fact]
    public void Reversal_OfATransactionThatWasNeverRecorded_IsAProgrammingError()
    {
        var notRecorded = LedgerTransaction.PaymentApproved(Payment(50m), Actor, Now).Value;

        Assert.Throws<ArgumentException>(() => LedgerTransaction.Reversal(notRecorded, "Error", Actor, Now));
    }

    private static ApprovedPayment Payment(decimal amount, PaymentMethod method = PaymentMethod.Qr) =>
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), method, new Money(amount, "BOB"));

    /// <summary>Gives each entry an account, as the ledger does when it records the transaction.</summary>
    private static LedgerTransaction Recorded(ApprovedPayment payment)
    {
        var transaction = LedgerTransaction.PaymentApproved(payment, Actor, Now).Value;
        foreach (var entry in transaction.Entries)
        {
            entry.AssignAccount(Guid.CreateVersion7());
        }

        return transaction;
    }
}
