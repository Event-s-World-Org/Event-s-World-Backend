using EventsWorld.Modules.Files.Application;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace EventsWorld.Modules.Files.Infrastructure.Storage;

/// <summary>
/// Readiness check for Cloudflare R2 buckets, attached to <c>/health/ready</c> via the <c>ready</c> tag.
/// </summary>
internal sealed class R2HealthCheck(IFileStorage fileStorage) : IHealthCheck
{
    public const string CheckName = "r2";
    public const string ReadyTag = "ready";

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var isHealthy = await fileStorage.CheckHealthAsync(cancellationToken).ConfigureAwait(false);
        return isHealthy
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Cloudflare R2 is unreachable.");
    }
}
