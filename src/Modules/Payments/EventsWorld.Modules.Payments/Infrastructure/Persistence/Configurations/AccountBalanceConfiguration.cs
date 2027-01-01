using EventsWorld.Modules.Payments.Contracts;
using EventsWorld.Modules.Payments.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventsWorld.Modules.Payments.Infrastructure.Persistence.Configurations;

internal sealed class AccountBalanceConfiguration : IEntityTypeConfiguration<AccountBalance>
{
    public void Configure(EntityTypeBuilder<AccountBalance> builder)
    {
        builder.HasNoKey();
        builder.ToView("account_balances");

        builder.Property(b => b.Type)
            .HasConversion(type => LedgerValues.ToDatabase(type), value => LedgerValues.ToAccountType(value));
        builder.Property(b => b.Method)
            .HasConversion(
                method => LedgerValues.ToDatabase(method!.Value),
                value => (PaymentMethod?)LedgerValues.ToPaymentMethod(value));
        builder.Property(b => b.Currency).HasColumnType("char(3)");
    }
}
