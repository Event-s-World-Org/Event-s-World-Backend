namespace EventsWorld.Modules.Payments.Domain;

internal enum LedgerAccountType
{
    /// <summary>Money the organizer holds, one account per payment method.</summary>
    OrganizerCash,

    /// <summary>What participants have paid for their registrations.</summary>
    RegistrationRevenue,

    /// <summary>Money owed to participants. Reserved for refunds.</summary>
    RefundsPayable,

    /// <summary>What the platform charges. Reserved for a future version.</summary>
    PlatformFees,
}
