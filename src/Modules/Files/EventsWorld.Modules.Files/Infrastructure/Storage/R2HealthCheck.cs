using EventsWorld.Modules.Files.Application;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace EventsWorld.Modules.Files.Infrastructure.Storage;

/// <summary>
/// Readiness check for Cloudflare R2 buckets, attached to <c>/health/ready</c> via the <c>ready</c> tag.
/// Listing a bucket is a billed R2 operation and hosts probe every few seconds, so a healthy result
/// is reused for <see cref="HealthyResultLifetime"/>. Failures are always checked again.
/// Registered as a singleton to keep that result between probes.
/// </summary>
internal sealed class R2HealthCheck(IFileStorage fileStorage, TimeProvider timeProvider) : IHealthCheck
{
    public const string CheckName = "r2";
    public const string ReadyTag = "ready";

    public static readonly TimeSpan HealthyResultLifetime = TimeSpan.FromMinutes(1);

    private long _healthyUntilTicks;

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        if (now.UtcTicks < Interlocked.Read(ref _healthyUntilTicks))
        {
            return HealthCheckResult.Healthy();
        }

        if (!await fileStorage.CheckHealthAsync(cancellationToken).ConfigureAwait(false))
        {
            return HealthCheckResult.Unhealthy("Cloudflare R2 is unreachable.");
        }

        Interlocked.Exchange(ref _healthyUntilTicks, (now + HealthyResultLifetime).UtcTicks);
        return HealthCheckResult.Healthy();
    }
}
