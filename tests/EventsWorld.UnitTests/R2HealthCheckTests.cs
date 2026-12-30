using EventsWorld.Modules.Files.Application;
using EventsWorld.Modules.Files.Contracts;
using EventsWorld.Modules.Files.Domain;
using EventsWorld.Modules.Files.Infrastructure.Storage;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace EventsWorld.UnitTests;

public sealed class R2HealthCheckTests
{
    private readonly FakeStorage _storage = new();
    private readonly ManualTime _time = new();

    [Fact]
    public async Task HealthyResult_IsReusedForAMinute()
    {
        var check = new R2HealthCheck(_storage, _time);

        await CheckAsync(check);
        _time.Now += TimeSpan.FromSeconds(59);
        Assert.Equal(HealthStatus.Healthy, await CheckAsync(check));
        Assert.Equal(1, _storage.Checks);

        _time.Now += TimeSpan.FromSeconds(1);
        await CheckAsync(check);
        Assert.Equal(2, _storage.Checks);
    }

    [Fact]
    public async Task Failure_IsNeverReused()
    {
        var check = new R2HealthCheck(_storage, _time);

        _storage.IsHealthy = false;
        Assert.Equal(HealthStatus.Unhealthy, await CheckAsync(check));

        _storage.IsHealthy = true;
        Assert.Equal(HealthStatus.Healthy, await CheckAsync(check));
        Assert.Equal(2, _storage.Checks);
    }

    private static async Task<HealthStatus> CheckAsync(R2HealthCheck check) =>
        (await check.CheckHealthAsync(new HealthCheckContext())).Status;

    private sealed class ManualTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2027, 1, 15, 14, 30, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeStorage : IFileStorage
    {
        public bool IsHealthy { get; set; } = true;

        public int Checks { get; private set; }

        public string PublicBucketName => "public";

        public string PrivateBucketName => "private";

        public Task<bool> CheckHealthAsync(CancellationToken cancellationToken = default)
        {
            Checks++;
            return Task.FromResult(IsHealthy);
        }

        public Task UploadAsync(
            FileBucketKind bucketKind,
            string objectKey,
            Stream content,
            long contentLength,
            string contentType,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task DeleteAsync(
            FileBucketKind bucketKind,
            string objectKey,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public FileAccessUrl GetAccessUrl(
            FileBucketKind bucketKind,
            string objectKey,
            DateTimeOffset now,
            TimeSpan signedUrlLifetime) => throw new NotSupportedException();
    }
}
