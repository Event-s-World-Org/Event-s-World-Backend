namespace EventsWorld.Modules.Payments.Domain;

internal enum LedgerTransactionType
{
    PaymentApproved,

    /// <summary>Corrects an approval made by mistake. Never used for refunds, which have their own types.</summary>
    Reversal,

    /// <summary>Reserved for refunds.</summary>
    RefundPending,

    /// <summary>Reserved for refunds.</summary>
    RefundPaid,
}
