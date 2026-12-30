using EventsWorld.Modules.Payments.Contracts;

namespace EventsWorld.Modules.Payments.Domain;

/// <summary>What identifies an account: an event has one per type, payment method and currency.</summary>
internal sealed record LedgerAccountKey
{
    private LedgerAccountKey(Guid eventId, LedgerAccountType type, PaymentMethod? method, string currency)
    {
        EventId = eventId;
        Type = type;
        Method = method;
        Currency = currency;
    }

    public Guid EventId { get; }

    public LedgerAccountType Type { get; }

    /// <summary>Only for <see cref="LedgerAccountType.OrganizerCash"/>.</summary>
    public PaymentMethod? Method { get; }

    public string Currency { get; }

    public static LedgerAccountKey OrganizerCash(Guid eventId, PaymentMethod method, string currency) =>
        new(eventId, LedgerAccountType.OrganizerCash, method, currency);

    public static LedgerAccountKey RegistrationRevenue(Guid eventId, string currency) =>
        new(eventId, LedgerAccountType.RegistrationRevenue, method: null, currency);
}
