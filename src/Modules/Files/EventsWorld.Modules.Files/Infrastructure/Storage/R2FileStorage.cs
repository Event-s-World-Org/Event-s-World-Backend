using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using EventsWorld.Modules.Files.Application;
using EventsWorld.Modules.Files.Contracts;
using EventsWorld.Modules.Files.Domain;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EventsWorld.Modules.Files.Infrastructure.Storage;

/// <summary>
/// Cloudflare R2 / S3-compatible implementation of <see cref="IFileStorage"/> using <c>AWSSDK.S3</c>.
/// Never logs object keys or credentials.
/// </summary>
internal sealed partial class R2FileStorage : IFileStorage, IDisposable
{
    private const string PublicCacheControl = "public, max-age=31536000, immutable";
    private const string PrivateCacheControl = "private, no-store";

    private readonly AmazonS3Client _client;
    private readonly string _cdnBaseUrl;
    private readonly bool _isHttps;
    private readonly ILogger<R2FileStorage> _logger;

    public R2FileStorage(IOptions<R2Options> options, ILogger<R2FileStorage> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        var config = options.Value;
        PublicBucketName = config.PublicBucket;
        PrivateBucketName = config.PrivateBucket;
        _cdnBaseUrl = config.PublicCdnBaseUrl.TrimEnd('/');
        _isHttps = new Uri(config.ServiceUrl!).Scheme == Uri.UriSchemeHttps;

        var credentials = new BasicAWSCredentials(config.AccessKeyId, config.SecretAccessKey);
        var s3Config = new AmazonS3Config
        {
            ServiceURL = config.ServiceUrl,
            ForcePathStyle = config.ForcePathStyle,
            AuthenticationRegion = "auto",
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        };

        _client = new AmazonS3Client(credentials, s3Config);
    }

    public string PublicBucketName { get; }

    public string PrivateBucketName { get; }

    public async Task UploadAsync(
        FileBucketKind bucketKind,
        string objectKey,
        Stream content,
        long contentLength,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var bucketName = ResolveBucket(bucketKind);
        var cacheControl = bucketKind == FileBucketKind.Public ? PublicCacheControl : PrivateCacheControl;

        var request = new PutObjectRequest
        {
            BucketName = bucketName,
            Key = objectKey,
            InputStream = content,
            ContentType = contentType,
            AutoCloseStream = false,
            // R2 does not support the SDK's streaming signature, and the SDK only allows unsigned
            // payloads over HTTPS. A local S3 server on plain HTTP gets a signed payload instead.
            DisablePayloadSigning = _isHttps,
            Headers =
            {
                ContentLength = contentLength,
                CacheControl = cacheControl,
            },
        };

        await _client.PutObjectAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteAsync(
        FileBucketKind bucketKind,
        string objectKey,
        CancellationToken cancellationToken = default)
    {
        var request = new DeleteObjectRequest
        {
            BucketName = ResolveBucket(bucketKind),
            Key = objectKey,
        };

        await _client.DeleteObjectAsync(request, cancellationToken).ConfigureAwait(false);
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
                $"{_cdnBaseUrl}/{objectKey}",
                IsPublic: true,
                ExpiresAt: null);
        }

        var expiresAt = now.Add(signedUrlLifetime);
        var request = new GetPreSignedUrlRequest
        {
            BucketName = PrivateBucketName,
            Key = objectKey,
            Verb = HttpVerb.GET,
            Protocol = _isHttps ? Protocol.HTTPS : Protocol.HTTP,
            Expires = expiresAt.UtcDateTime,
            ResponseHeaderOverrides = new ResponseHeaderOverrides
            {
                CacheControl = PrivateCacheControl,
            },
        };

        var url = _client.GetPreSignedURL(request);
        return new FileAccessUrl(url, IsPublic: false, ExpiresAt: expiresAt);
    }

    public async Task<bool> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _client.ListObjectsV2Async(new ListObjectsV2Request
            {
                BucketName = PublicBucketName,
                MaxKeys = 1,
            }, cancellationToken).ConfigureAwait(false);

            await _client.ListObjectsV2Async(new ListObjectsV2Request
            {
                BucketName = PrivateBucketName,
                MaxKeys = 1,
            }, cancellationToken).ConfigureAwait(false);

            return true;
        }
        catch (Exception ex) when (ex is AmazonS3Exception or HttpRequestException or TimeoutException or OperationCanceledException)
        {
            LogHealthCheckFailed(_logger, ex);
            return false;
        }
    }

    public void Dispose() => _client.Dispose();

    private string ResolveBucket(FileBucketKind bucketKind) =>
        bucketKind == FileBucketKind.Public ? PublicBucketName : PrivateBucketName;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cloudflare R2 readiness check failed.")]
    private static partial void LogHealthCheckFailed(ILogger logger, Exception exception);
}
