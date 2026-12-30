using EventsWorld.Modules.Files.Contracts;
using EventsWorld.Modules.Files.Domain;
using EventsWorld.Shared.Kernel.Results;
using Microsoft.Extensions.Logging;

namespace EventsWorld.Modules.Files.Application;

internal sealed partial class FilesService(
    IFileStorage fileStorage,
    IFileStore fileStore,
    TimeProvider timeProvider,
    ILogger<FilesService> logger) : IFilesModule
{
    public static readonly TimeSpan SignedUrlLifetime = TimeSpan.FromMinutes(5);

    public async Task<Result<StoredFileDto>> UploadAsync(
        UploadFileRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Content);

        if (!FilePurposePolicy.TryGet(request.Purpose, out var policy))
        {
            return FileErrors.InvalidPurpose;
        }

        var inspection = await FileContentInspector
            .InspectAsync(request.Content, policy, cancellationToken)
            .ConfigureAwait(false);

        if (inspection.IsFailure)
        {
            return Result.Failure<StoredFileDto>(inspection.Error);
        }

        using var inspected = inspection.Value;
        var bucketName = policy.IsPublic ? fileStorage.PublicBucketName : fileStorage.PrivateBucketName;
        var objectKey = policy.BuildObjectKey(inspected.Extension);

        await fileStorage
            .UploadAsync(
                policy.BucketKind,
                objectKey,
                inspected.Content,
                inspected.SizeBytes,
                inspected.ContentType,
                cancellationToken)
            .ConfigureAwait(false);

        var createdAt = timeProvider.GetUtcNow();
        var retainUntil = policy.ComputeRetainUntil(createdAt);

        var storedFile = StoredFile.Create(
            bucketName,
            objectKey,
            request.Purpose,
            inspected.ContentType,
            inspected.SizeBytes,
            inspected.Sha256,
            request.UploadedByUserId,
            request.UploadedByRegistrationId,
            createdAt,
            retainUntil);

        try
        {
            await fileStore.AddAsync(storedFile, cancellationToken).ConfigureAwait(false);
            await fileStore.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LogMetadataSaveFailed(logger, ex, storedFile.Id, request.Purpose);
            await TryDeleteOrphanAsync(policy.BucketKind, objectKey, storedFile.Id).ConfigureAwait(false);
            throw;
        }

        LogFileUploaded(logger, storedFile.Id, request.Purpose, storedFile.ContentType, storedFile.SizeBytes);
        return storedFile.ToDto();
    }

    public async Task<Result<FileAccessUrl>> GetSignedUrlAsync(
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        var storedFile = await fileStore.GetByIdAsync(fileId, cancellationToken).ConfigureAwait(false);
        if (storedFile is null)
        {
            return FileErrors.NotFound;
        }

        if (storedFile.IsDeleted)
        {
            return FileErrors.Deleted;
        }

        if (!FilePurposePolicy.TryGet(storedFile.Purpose, out var policy))
        {
            return FileErrors.InvalidPurpose;
        }

        var accessUrl = fileStorage.GetAccessUrl(
            policy.BucketKind,
            storedFile.ObjectKey,
            timeProvider.GetUtcNow(),
            SignedUrlLifetime);

        return accessUrl;
    }

    public async Task<Result<StoredFileDto>> GetMetadataAsync(
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        var storedFile = await fileStore.GetByIdAsync(fileId, cancellationToken).ConfigureAwait(false);
        if (storedFile is null)
        {
            return FileErrors.NotFound;
        }

        return storedFile.ToDto();
    }

    private async Task TryDeleteOrphanAsync(FileBucketKind bucketKind, string objectKey, Guid fileId)
    {
        try
        {
            await fileStorage.DeleteAsync(bucketKind, objectKey, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception cleanupEx)
        {
            LogOrphanCleanupFailed(logger, cleanupEx, fileId);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Stored file {FileId} for purpose {Purpose} ({ContentType}, {SizeBytes} bytes).")]
    private static partial void LogFileUploaded(ILogger logger, Guid fileId, FilePurpose purpose, string contentType, long sizeBytes);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to persist metadata for file {FileId} ({Purpose}); attempting storage cleanup.")]
    private static partial void LogMetadataSaveFailed(ILogger logger, Exception ex, Guid fileId, FilePurpose purpose);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to delete orphan storage object for file {FileId}.")]
    private static partial void LogOrphanCleanupFailed(ILogger logger, Exception ex, Guid fileId);
}
