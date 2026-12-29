using System.Security.Cryptography;
using EventsWorld.IntegrationTests.Infrastructure;
using EventsWorld.Modules.Files.Contracts;
using EventsWorld.Modules.Files.Domain;
using EventsWorld.Modules.Files.Infrastructure.Jobs;
using EventsWorld.Modules.Files.Infrastructure.Persistence;
using EventsWorld.Modules.Files.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EventsWorld.IntegrationTests.Files;

[Collection(DatabaseTestGroup.Name)]
public sealed class FilesModuleTests(PostgresFixture database)
{
    private static readonly byte[] MinimalPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x01, 0x02, 0x03];
    private static readonly byte[] MinimalPdf = "%PDF-1.7\n%voucher\n"u8.ToArray();

    [Fact]
    public async Task UploadCover_ShouldStorePublicMetadataWithoutRetention_AndReturnPublicCdnUrl()
    {
        using var scope = database.Api.Services.CreateScope();
        var filesModule = scope.ServiceProvider.GetRequiredService<IFilesModule>();

        using var content = new MemoryStream(MinimalPng);
        var upload = await filesModule.UploadAsync(new UploadFileRequest(FilePurpose.EventCover, content, "image/png"));

        Assert.True(upload.IsSuccess);
        Assert.Equal(FilePurpose.EventCover, upload.Value.Purpose);
        Assert.Equal("image/png", upload.Value.ContentType);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(MinimalPng)), upload.Value.Sha256);
        Assert.Null(upload.Value.RetainUntil);
        Assert.Null(upload.Value.DeletedAt);

        var accessUrl = await filesModule.GetSignedUrlAsync(upload.Value.Id);
        Assert.True(accessUrl.IsSuccess);
        Assert.True(accessUrl.Value.IsPublic);
        Assert.Null(accessUrl.Value.ExpiresAt);
        Assert.StartsWith("https://cdn.local.eventsworld.test/covers/", accessUrl.Value.Url, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UploadVoucher_ShouldSetFiveYearRetention_AndReturnFiveMinutePrivateSignedUrl()
    {
        using var scope = database.Api.Services.CreateScope();
        var filesModule = scope.ServiceProvider.GetRequiredService<IFilesModule>();

        using var content = new MemoryStream(MinimalPdf);
        var upload = await filesModule.UploadAsync(new UploadFileRequest(FilePurpose.PaymentVoucher, content, "application/pdf"));

        Assert.True(upload.IsSuccess);
        Assert.Equal("application/pdf", upload.Value.ContentType);
        Assert.NotNull(upload.Value.RetainUntil);
        Assert.True(upload.Value.RetainUntil >= upload.Value.CreatedAt.AddYears(5).AddMinutes(-1));

        var accessUrl = await filesModule.GetSignedUrlAsync(upload.Value.Id);
        Assert.True(accessUrl.IsSuccess);
        Assert.False(accessUrl.Value.IsPublic);
        Assert.NotNull(accessUrl.Value.ExpiresAt);
        Assert.Contains("private%2C%20no-store", accessUrl.Value.Url, StringComparison.Ordinal);
        Assert.InRange((accessUrl.Value.ExpiresAt!.Value - DateTimeOffset.UtcNow).TotalMinutes, 4.5, 5.1);
    }

    [Fact]
    public async Task RetentionJob_ShouldDeleteExpiredObject_KeepMetadataAndHash_AndLeaveActiveFilesUntouched()
    {
        using var scope = database.Api.Services.CreateScope();
        var filesModule = scope.ServiceProvider.GetRequiredService<IFilesModule>();
        var dbContext = scope.ServiceProvider.GetRequiredService<FilesDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<InMemoryFileStorage>();
        var retentionJob = scope.ServiceProvider.GetRequiredService<FilesRetentionJob>();

        using var expiredStream = new MemoryStream(MinimalPdf);
        var expiredUpload = await filesModule.UploadAsync(new UploadFileRequest(FilePurpose.PaymentVoucher, expiredStream));
        Assert.True(expiredUpload.IsSuccess);

        using var activeStream = new MemoryStream(MinimalPdf);
        var activeUpload = await filesModule.UploadAsync(new UploadFileRequest(FilePurpose.PaymentVoucher, activeStream));
        Assert.True(activeUpload.IsSuccess);

        // Move RetainUntil into the past for the expired record only.
        var expiredEntity = await dbContext.StoredFiles.FirstAsync(f => f.Id == expiredUpload.Value.Id);
        var expiredObjectKey = expiredEntity.ObjectKey;
        Assert.True(storage.Contains(FileBucketKind.Private, expiredObjectKey));

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE files.stored_files SET retain_until = now() - interval '1 day' WHERE id = {expiredUpload.Value.Id}");
        dbContext.ChangeTracker.Clear();

        var purgedCount = await retentionJob.PurgeExpiredFilesAsync(dbContext, storage);
        Assert.True(purgedCount >= 1);
        Assert.False(storage.Contains(FileBucketKind.Private, expiredObjectKey));

        // Metadata and SHA-256 remain intact after retention purge.
        var metadata = await filesModule.GetMetadataAsync(expiredUpload.Value.Id);
        Assert.True(metadata.IsSuccess);
        Assert.NotNull(metadata.Value.DeletedAt);
        Assert.Equal(expiredUpload.Value.Sha256, metadata.Value.Sha256);

        // Deleted fileS can no longer generate a signed URL.
        var deletedUrl = await filesModule.GetSignedUrlAsync(expiredUpload.Value.Id);
        Assert.True(deletedUrl.IsFailure);
        Assert.Equal("files.deleted", deletedUrl.Error.Code);

        // Active file remains untouched.
        var activeUrl = await filesModule.GetSignedUrlAsync(activeUpload.Value.Id);
        Assert.True(activeUrl.IsSuccess);
    }
}
