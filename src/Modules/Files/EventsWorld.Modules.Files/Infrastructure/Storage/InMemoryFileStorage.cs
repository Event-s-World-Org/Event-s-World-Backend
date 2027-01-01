using System.Collections.Concurrent;
using EventsWorld.Modules.Files.Application;
using EventsWorld.Modules.Files.Contracts;
using EventsWorld.Modules.Files.Domain;

namespace EventsWorld.Modules.Files.Infrastructure.Storage;

/// <summary>
/// In-memory <see cref="IFileStorage"/> for local development without an S3 server and for automated tests.
/// </summary>
internal sealed class InMemoryFileStorage : IFileStorage
{
    public const string DefaultPublicBucket = "ew-public-local";
    public const string DefaultPrivateBucket = "ew-private-local";

    private readonly ConcurrentDictionary<(string Bucket, string Key), StoredBlob> _blobs = new();

    public string PublicBucketName => DefaultPublicBucket;

    public string PrivateBucketName => DefaultPrivateBucket;

    public async Task UploadAsync(
        FileBucketKind bucketKind,
        string objectKey,
        Stream content,
        long contentLength,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);

        var cacheControl = bucketKind == FileBucketKind.Public
            ? "public, max-age=31536000, immutable"
            : "private, no-store";

        var bucket = ResolveBucket(bucketKind);
        _blobs[(bucket, objectKey)] = new StoredBlob(buffer.ToArray(), contentType, cacheControl);
    }

    public Task DeleteAsync(
        FileBucketKind bucketKind,
        string objectKey,
        CancellationToken cancellationToken = default)
    {
        var bucket = ResolveBucket(bucketKind);
        _blobs.TryRemove((bucket, objectKey), out _);
        return Task.CompletedTask;
    }

    public FileAccessUrl GetAccessUrl(
        FileBucketKind bucketKind,
        string objectKey,
        DateTimeOffset now,
        TimeSpan signedUrlLifetime)
    {
        if (bucketKind == FileBucketKind.Public)
        {
            return new FileAccessUrl(
                $"https://cdn.local.eventsworld.test/{objectKey}",
                IsPublic: true,
                ExpiresAt: null);
        }

        var expiresAt = now.Add(signedUrlLifetime);
        var url = $"https://private.local.eventsworld.test/{objectKey}?X-Amz-Expires={(int)signedUrlLifetime.TotalSeconds}&expires={expiresAt.ToUnixTimeSeconds()}&response-cache-control=private%2C%20no-store";
        return new FileAccessUrl(url, IsPublic: false, ExpiresAt: expiresAt);
    }

    public Task<bool> CheckHealthAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    internal bool Contains(FileBucketKind bucketKind, string objectKey) =>
        _blobs.ContainsKey((ResolveBucket(bucketKind), objectKey));

    private string ResolveBucket(FileBucketKind bucketKind) =>
        bucketKind == FileBucketKind.Public ? PublicBucketName : PrivateBucketName;

    private sealed record StoredBlob(byte[] Data, string ContentType, string CacheControl);
}
