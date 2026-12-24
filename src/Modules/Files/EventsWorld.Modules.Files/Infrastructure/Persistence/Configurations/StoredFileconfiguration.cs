using EventsWorld.Modules.Files.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventsWorld.Modules.Files.Infrastructure.Persistence.Configurations;

internal sealed class StoredFileConfiguration : IEntityTypeConfiguration<StoredFile>
{
    public void Configure(EntityTypeBuilder<StoredFile> builder)
    {
        builder.ToTable("stored_files");

        builder.HasKey(f => f.Id);

        builder.Property(f => f.Bucket)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(f => f.ObjectKey)
            .HasMaxLength(512)
            .IsRequired();

        builder.Property(f => f.Purpose)
            .HasConversion<string>()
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

        builder.Property(f => f.UploaderId);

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
}
