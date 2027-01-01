using EventsWorld.Modules.Files.Contracts;
using EventsWorld.Modules.Files.Domain;

namespace EventsWorld.Modules.Files.Application;

/// <summary>
/// Port for object storage operations (Cloudflare R2 in production, an S3-compatible server or InMemory in dev, InMemory in tests).
/// </summary>
internal interface IFileStorage
{
    string PublicBucketName { get; }

    string PrivateBucketName { get; }

    Task UploadAsync(
        FileBucketKind bucketKind,
        string objectKey,
        Stream content,
        long contentLength,
        string contentType,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        FileBucketKind bucketKind,
        string objectKey,
        CancellationToken cancellationToken = default);

    FileAccessUrl GetAccessUrl(
        FileBucketKind bucketKind,
        string objectKey,
        DateTimeOffset now,
        TimeSpan signedUrlLifetime);

    Task<bool> CheckHealthAsync(CancellationToken cancellationToken = default);
}
