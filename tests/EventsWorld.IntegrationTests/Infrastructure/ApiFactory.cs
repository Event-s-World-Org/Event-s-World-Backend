using EventsWorld.Api.Auth;
using EventsWorld.Shared.Infrastructure.Api;
using FluentValidation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EventsWorld.IntegrationTests.Infrastructure;

/// <summary>
/// In-memory API host for integration tests (Development environment), with optional configuration
/// overrides and the test-only endpoints of <see cref="TestEndpoints"/>.
/// Disables the background outbox worker by default so tests can trigger outbox processing deterministically.
/// Authentication uses <see cref="TestTokens"/>: a local signing key and a fake JWKS, no real Supabase.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly Dictionary<string, string?> _settings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ConnectionStrings:Database"] = "",
        ["ConnectionStrings:Migrations"] = "",
        ["Notifications:WorkerEnabled"] = "false",
        ["Resend:Provider"] = "Development",
        ["Files:R2:Provider"] = "InMemory",
        ["Files:R2:RetentionJobEnabled"] = "false",
        ["Auth:Supabase:Url"] = TestTokens.SupabaseUrl,
        ["Auth:Participant:SigningKeys:0"] = TestTokens.ParticipantKey,
        ["Auth:Participant:SigningKeys:1"] = TestTokens.PreviousParticipantKey,
    };

    public ApiFactory WithSetting(string key, string? value)
    {
        _settings[key] = value;
        return this;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSolutionContentRoot();

        foreach (var (key, value) in _settings)
        {
            builder.UseSetting(key, value);
        }

        // Prevent local user-secrets (loaded in Development) from leaking into integration tests.
        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(_settings));

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IStartupFilter, ClientIpStartupFilter>();
            services.AddSingleton<IApiEndpoints, TestEndpoints>();
            services.AddScoped<IValidator<EchoRequest>, EchoRequestValidator>();
            services.AddHttpClient(SupabaseAuthOptions.JwksHttpClient)
                .ConfigurePrimaryHttpMessageHandler(() => new FakeJwksHandler());
        });
    }
}

internal static class WebHostBuilderExtensions
{
    /// <summary>
    /// Mvc.Testing computes the content root in MSBuild, which breaks when a parent folder has an
    /// apostrophe (e.g. "Event'sWorld"). Point it at the API project explicitly.
    /// </summary>
    public static IWebHostBuilder UseSolutionContentRoot(this IWebHostBuilder builder) =>
        builder.UseContentRoot(SolutionPaths.ApiProject);
}
