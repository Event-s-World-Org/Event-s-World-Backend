namespace EventsWorld.Modules.Files.Infrastructure.Storage;

/// <summary>Configuration options for Cloudflare R2 object storage (TS-007).</summary>
internal sealed class R2Options
{
    public const string Section = "Files:R2";

    /// <summary>Storage provider: <c>R2</c> (production default; also any S3-compatible server, such as the local one in docker-compose.yml) or <c>InMemory</c> (Development/tests only).</summary>
    public string Provider { get; set; } = "R2";

    /// <summary>S3-compatible endpoint URL (e.g. https://&lt;accountId&gt;.r2.cloudflarestorage.com or http://localhost:7070).</summary>
    public string? ServiceUrl { get; set; }

    public string? AccessKeyId { get; set; }

    public string? SecretAccessKey { get; set; }

    /// <summary>Bucket name for public assets (event covers).</summary>
    public string PublicBucket { get; set; } = string.Empty;

    /// <summary>Bucket name for private assets (payment QRs, vouchers, refund proofs).</summary>
    public string PrivateBucket { get; set; } = string.Empty;

    /// <summary>Public CDN base URL fronting the public bucket (e.g. https://cdn.eventsworld.app).</summary>
    public string PublicCdnBaseUrl { get; set; } = string.Empty;

    /// <summary>Uses path-style S3 addressing (required for local S3 servers and custom endpoints).</summary>
    public bool ForcePathStyle { get; set; } = true;

    /// <summary>Whether the daily retention background job is enabled.</summary>
    public bool RetentionJobEnabled { get; set; } = true;
}
