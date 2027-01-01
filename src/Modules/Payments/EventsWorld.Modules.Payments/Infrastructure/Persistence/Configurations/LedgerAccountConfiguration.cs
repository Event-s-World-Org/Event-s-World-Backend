using EventsWorld.Modules.Payments.Contracts;
using EventsWorld.Modules.Payments.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventsWorld.Modules.Payments.Infrastructure.Persistence.Configurations;

internal sealed class LedgerAccountConfiguration : IEntityTypeConfiguration<LedgerAccount>
{
    public void Configure(EntityTypeBuilder<LedgerAccount> builder)
    {
        builder.ToTable("ledger_accounts", table =>
        {
            table.HasCheckConstraint(
                "ck_ledger_accounts_type",
                "type IN ('organizer_cash', 'registration_revenue', 'refunds_payable', 'platform_fees')");
            table.HasCheckConstraint(
                "ck_ledger_accounts_method",
                "(type = 'organizer_cash' AND method IS NOT NULL AND method IN ('qr', 'cash')) OR (type <> 'organizer_cash' AND method IS NULL)");
            table.HasCheckConstraint("ck_ledger_accounts_currency", "currency ~ '^[A-Z]{3}$'");
        });

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.Type)
            .HasConversion(type => LedgerValues.ToDatabase(type), value => LedgerValues.ToAccountType(value));
        builder.Property(a => a.Method)
            .HasConversion(
                method => LedgerValues.ToDatabase(method!.Value),
                value => (PaymentMethod?)LedgerValues.ToPaymentMethod(value));
        builder.Property(a => a.Currency).HasColumnType("char(3)");

        // Null methods count as equal, so an event cannot get two revenue accounts.
        builder.HasIndex(a => new { a.EventId, a.Type, a.Method, a.Currency })
            .IsUnique()
            .AreNullsDistinct(false);
    }
}
