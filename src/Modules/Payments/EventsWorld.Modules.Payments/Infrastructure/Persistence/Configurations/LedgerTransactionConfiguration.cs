using EventsWorld.Modules.Payments.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventsWorld.Modules.Payments.Infrastructure.Persistence.Configurations;

internal sealed class LedgerTransactionConfiguration : IEntityTypeConfiguration<LedgerTransaction>
{
    public void Configure(EntityTypeBuilder<LedgerTransaction> builder)
    {
        builder.ToTable("ledger_transactions", table =>
        {
            table.HasCheckConstraint(
                "ck_ledger_transactions_type",
                "type IN ('payment_approved', 'reversal', 'refund_pending', 'refund_paid')");
            table.HasCheckConstraint(
                "ck_ledger_transactions_payment",
                "type <> 'payment_approved' OR payment_submission_id IS NOT NULL");
            table.HasCheckConstraint(
                "ck_ledger_transactions_reversal",
                "(type = 'reversal') = (reversed_transaction_id IS NOT NULL)");
            table.HasCheckConstraint(
                "ck_ledger_transactions_reversal_reason",
                "type <> 'reversal' OR (reason IS NOT NULL AND btrim(reason) <> '')");
            table.HasCheckConstraint("ck_ledger_transactions_entry_count", "entry_count >= 2");
        });

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Ignore(t => t.DomainEvents);

        builder.Property(t => t.Type)
            .HasConversion(type => LedgerValues.ToDatabase(type), value => LedgerValues.ToTransactionType(value));

        builder.HasMany(t => t.Entries)
            .WithOne()
            .HasForeignKey(e => e.TransactionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<LedgerTransaction>()
            .WithMany()
            .HasForeignKey(t => t.ReversedTransactionId)
            .OnDelete(DeleteBehavior.Restrict);

        // An approval can be reversed once, and a payment attempt can be approved once.
        builder.HasIndex(t => t.ReversedTransactionId).IsUnique();
        builder.HasIndex(t => t.PaymentSubmissionId)
            .IsUnique()
            .HasFilter("type = 'payment_approved'");
        builder.HasIndex(t => new { t.EventId, t.OccurredAt });
        builder.HasIndex(t => t.RegistrationId);
    }
}
