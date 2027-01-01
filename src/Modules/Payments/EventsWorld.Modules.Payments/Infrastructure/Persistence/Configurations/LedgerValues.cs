using EventsWorld.Modules.Payments.Contracts;
using EventsWorld.Modules.Payments.Domain;

namespace EventsWorld.Modules.Payments.Infrastructure.Persistence.Configurations;

/// <summary>How the ledger enums are written in the database.</summary>
internal static class LedgerValues
{
    public static string ToDatabase(LedgerAccountType type) => type switch
    {
        LedgerAccountType.OrganizerCash => "organizer_cash",
        LedgerAccountType.RegistrationRevenue => "registration_revenue",
        LedgerAccountType.RefundsPayable => "refunds_payable",
        LedgerAccountType.PlatformFees => "platform_fees",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown ledger account type."),
    };

    public static LedgerAccountType ToAccountType(string value) => value switch
    {
        "organizer_cash" => LedgerAccountType.OrganizerCash,
        "registration_revenue" => LedgerAccountType.RegistrationRevenue,
        "refunds_payable" => LedgerAccountType.RefundsPayable,
        "platform_fees" => LedgerAccountType.PlatformFees,
        _ => throw new InvalidOperationException($"Unknown ledger account type '{value}'."),
    };

    public static string ToDatabase(LedgerTransactionType type) => type switch
    {
        LedgerTransactionType.PaymentApproved => "payment_approved",
        LedgerTransactionType.Reversal => "reversal",
        LedgerTransactionType.RefundPending => "refund_pending",
        LedgerTransactionType.RefundPaid => "refund_paid",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown ledger transaction type."),
    };

    public static LedgerTransactionType ToTransactionType(string value) => value switch
    {
        "payment_approved" => LedgerTransactionType.PaymentApproved,
        "reversal" => LedgerTransactionType.Reversal,
        "refund_pending" => LedgerTransactionType.RefundPending,
        "refund_paid" => LedgerTransactionType.RefundPaid,
        _ => throw new InvalidOperationException($"Unknown ledger transaction type '{value}'."),
    };

    public static string ToDatabase(PaymentMethod method) => method switch
    {
        PaymentMethod.Qr => "qr",
        PaymentMethod.Cash => "cash",
        _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown payment method."),
    };

    public static PaymentMethod ToPaymentMethod(string value) => value switch
    {
        "qr" => PaymentMethod.Qr,
        "cash" => PaymentMethod.Cash,
        _ => throw new InvalidOperationException($"Unknown payment method '{value}'."),
    };
}
