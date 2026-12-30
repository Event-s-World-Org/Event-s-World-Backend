using EventsWorld.Modules.Files.Contracts;
using EventsWorld.Modules.Files.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventsWorld.Modules.Files.Infrastructure.Persistence.Configurations;

internal sealed class StoredFileConfiguration : IEntityTypeConfiguration<StoredFile>
{
    public void Configure(EntityTypeBuilder<StoredFile> builder)
    {
        builder.ToTable("stored_files", table =>
        {
            table.HasCheckConstraint(
                "ck_stored_files_purpose",
                "purpose IN ('event_cover', 'payment_qr', 'payment_voucher', 'refund_proof')");
            table.HasCheckConstraint(
                "ck_stored_files_single_uploader",
                "uploaded_by_user_id IS NULL OR uploaded_by_registration_id IS NULL");
        });

        builder.HasKey(f => f.Id);

        builder.Property(f => f.Bucket)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(f => f.ObjectKey)
            .HasMaxLength(512)
            .IsRequired();

        builder.Property(f => f.Purpose)
            .HasConversion(purpose => ToDatabase(purpose), value => ToFilePurpose(value))
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(f => f.ContentType)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(f => f.SizeBytes)
            .IsRequired();

        builder.Property(f => f.Sha256)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(f => f.UploadedByUserId);

        builder.Property(f => f.UploadedByRegistrationId);

        builder.Property(f => f.CreatedAt)
            .IsRequired();

        builder.Property(f => f.RetainUntil);

        builder.Property(f => f.DeletedAt);

        builder.Ignore(f => f.IsDeleted);

        builder.HasIndex(f => new { f.Bucket, f.ObjectKey })
            .IsUnique();

        builder.HasIndex(f => f.RetainUntil)
            .HasFilter("retain_until IS NOT NULL AND deleted_at IS NULL");

        builder.HasIndex(f => f.Sha256);
    }

    internal static string ToDatabase(FilePurpose purpose) => purpose switch
    {
        FilePurpose.EventCover => "event_cover",
        FilePurpose.PaymentQr => "payment_qr",
        FilePurpose.PaymentVoucher => "payment_voucher",
        FilePurpose.RefundProof => "refund_proof",
        _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "Unknown file purpose."),
    };

    internal static FilePurpose ToFilePurpose(string value) => value switch
    {
        "event_cover" => FilePurpose.EventCover,
        "payment_qr" => FilePurpose.PaymentQr,
        "payment_voucher" => FilePurpose.PaymentVoucher,
        "refund_proof" => FilePurpose.RefundProof,
        _ => throw new InvalidOperationException($"Unknown file purpose '{value}'."),
    };
}
