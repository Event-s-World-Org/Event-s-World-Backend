using System.Net;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using EventsWorld.Modules.Files.Domain;
using EventsWorld.Modules.Files.Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EventsWorld.IntegrationTests.Files;

/// <summary>
/// The R2 client against a real S3-compatible server that checks signatures, the same one
/// docker-compose offers for local development. Docker must be running.
/// </summary>
public sealed class R2FileStorageTests : IAsyncLifetime
{
    private const int Port = 7070;
    private const string AccessKey = "ewtest";
    private const string SecretKey = "ewtestsecret";

    private static readonly byte[] Content = "comprobante"u8.ToArray();

    private readonly IContainer _server = new ContainerBuilder("versity/versitygw:v1.12.0")
        .WithEnvironment("ROOT_ACCESS_KEY", AccessKey)
        .WithEnvironment("ROOT_SECRET_KEY", SecretKey)
        .WithEntrypoint("sh", "-c")
        .WithCommand(
            "mkdir -p /data/files/public /data/files/private /data/meta && " +
            $"exec versitygw --region auto --port :{Port} posix --sidecar /data/meta /data/files")
        .WithPortBinding(Port, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Admin/S3 service listening on"))
        .Build();

    // Shared by the class: it sends no credentials, like anyone with the link.
    private static readonly HttpClient Anyone = new();

    private R2FileStorage _storage = null!;

    public async Task InitializeAsync()
    {
        await _server.StartAsync();
        _storage = CreateStorage();
    }

    public async Task DisposeAsync()
    {
        _storage?.Dispose();
        await _server.DisposeAsync();
    }

    [Fact]
    public async Task PrivateFile_OpensOnlyWithItsSignedUrl()
    {
        var key = await UploadPrivateAsync();

        var access = _storage.GetAccessUrl(FileBucketKind.Private, key, DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
        var signedUrl = new Uri(access.Url);

        using var signed = await Anyone.GetAsync(signedUrl);
        Assert.Equal(HttpStatusCode.OK, signed.StatusCode);
        Assert.Equal(Content, await signed.Content.ReadAsByteArrayAsync());
        Assert.Equal("application/pdf", signed.Content.Headers.ContentType?.MediaType);
        Assert.True(signed.Headers.CacheControl?.Private);
        Assert.True(signed.Headers.CacheControl?.NoStore);

        using var withoutSignature = await Anyone.GetAsync(new Uri(signedUrl.GetLeftPart(UriPartial.Path)));
        Assert.Equal(HttpStatusCode.Forbidden, withoutSignature.StatusCode);

        // The signature of one file does not open another one.
        var otherKey = await UploadPrivateAsync();
        using var otherFile = await Anyone.GetAsync(
            new Uri(access.Url.Replace(key, otherKey, StringComparison.Ordinal)));
        Assert.Equal(HttpStatusCode.Forbidden, otherFile.StatusCode);
    }

    [Fact]
    public async Task SignedUrl_StopsWorkingWhenItExpires()
    {
        var key = await UploadPrivateAsync();
        var url = new Uri(_storage
            .GetAccessUrl(FileBucketKind.Private, key, DateTimeOffset.UtcNow, TimeSpan.FromSeconds(2)).Url);

        await Task.Delay(TimeSpan.FromSeconds(4));

        using var response = await Anyone.GetAsync(url);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task DeletedFile_IsGone_EvenWithAValidUrl()
    {
        var key = await UploadPrivateAsync();
        var url = new Uri(_storage
            .GetAccessUrl(FileBucketKind.Private, key, DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5)).Url);

        await _storage.DeleteAsync(FileBucketKind.Private, key);

        using var response = await Anyone.GetAsync(url);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task HealthCheck_NeedsBothBuckets()
    {
        using var withoutPrivateBucket = CreateStorage(privateBucket: "does-not-exist");

        Assert.True(await _storage.CheckHealthAsync());
        Assert.False(await withoutPrivateBucket.CheckHealthAsync());
    }

    private async Task<string> UploadPrivateAsync()
    {
        var key = $"vouchers/{Guid.CreateVersion7():N}.pdf";
        using var content = new MemoryStream(Content);
        await _storage.UploadAsync(FileBucketKind.Private, key, content, Content.Length, "application/pdf");
        return key;
    }

    private R2FileStorage CreateStorage(string privateBucket = "private") =>
        new(
            Options.Create(new R2Options
            {
                ServiceUrl = $"http://{_server.Hostname}:{_server.GetMappedPublicPort(Port)}",
                AccessKeyId = AccessKey,
                SecretAccessKey = SecretKey,
                PublicBucket = "public",
                PrivateBucket = privateBucket,
                PublicCdnBaseUrl = "https://cdn.local.test",
                ForcePathStyle = true,
            }),
            NullLogger<R2FileStorage>.Instance);
}
