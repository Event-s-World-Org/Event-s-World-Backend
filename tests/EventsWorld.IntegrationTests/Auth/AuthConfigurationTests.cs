using EventsWorld.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace EventsWorld.IntegrationTests.Auth;

/// <summary>Outside Development the API refuses to start without its authentication settings.</summary>
public sealed class AuthConfigurationTests
{
    [Fact]
    public void Production_WithoutSupabaseUrlOrParticipantKeys_DoesNotStart()
    {
        using var factory = CreateProductionFactory(supabaseUrl: null, participantKey: null);

        var exception = Record.Exception(() => factory.Server);

        Assert.NotNull(exception);
        var message = Flatten(exception);
        Assert.Contains("Auth:Supabase:Url", message, StringComparison.Ordinal);
        Assert.Contains("Auth:Participant:SigningKeys", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Production_WithAShortParticipantKey_DoesNotStart()
    {
        using var factory = CreateProductionFactory(TestTokens.SupabaseUrl, Convert.ToBase64String(new byte[16]));

        var exception = Record.Exception(() => factory.Server);

        Assert.Contains("at least 32 bytes", Flatten(exception), StringComparison.Ordinal);
    }

    [Fact]
    public void Production_WithCompleteSettings_Starts()
    {
        using var factory = CreateProductionFactory(TestTokens.SupabaseUrl, TestTokens.ParticipantKey);

        Assert.Null(Record.Exception(() => factory.Server));
    }

    private static Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> CreateProductionFactory(
        string? supabaseUrl,
        string? participantKey) =>
        new ApiFactory()
            .WithSetting("Auth:Supabase:Url", supabaseUrl)
            .WithSetting("Auth:Participant:SigningKeys:0", participantKey)
            .WithSetting("Auth:Participant:SigningKeys:1", null)
            .WithSetting("Resend:Provider", "Resend")
            .WithSetting("Resend:ApiKey", "re_test")
            .WithSetting("Files:R2:Provider", "R2")
            .WithSetting("Files:R2:ServiceUrl", "https://example.r2.cloudflarestorage.com")
            .WithSetting("Files:R2:AccessKeyId", "test-access-key")
            .WithSetting("Files:R2:SecretAccessKey", "test-secret-key")
            .WithSetting("Files:R2:PublicBucket", "ew-public-test")
            .WithSetting("Files:R2:PrivateBucket", "ew-private-test")
            .WithSetting("Files:R2:PublicCdnBaseUrl", "https://cdn.eventsworld.test")
            .WithWebHostBuilder(builder => builder.UseEnvironment("Production"));

    private static string Flatten(Exception? exception) =>
        exception switch
        {
            null => string.Empty,
            AggregateException aggregate => string.Join(" | ", aggregate.InnerExceptions.Select(Flatten)),
            OptionsValidationException validation => string.Join(" | ", validation.Failures),
            _ => exception.Message + " | " + Flatten(exception.InnerException),
        };
}
