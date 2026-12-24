using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using EventsWorld.IntegrationTests.Infrastructure;
using EventsWorld.Shared.Infrastructure.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace EventsWorld.IntegrationTests.Auth;

/// <summary>
/// Authentication of both schemes with a local signing key and a fake JWKS (no Supabase, no database:
/// these requests are rejected before the role is read).
/// </summary>
public sealed class AuthenticationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    public static TheoryData<string> ProtectedEndpoints => new()
    {
        TestEndpoints.WhoAmI,
        TestEndpoints.AdminPing,
        TestEndpoints.RootProtected,
        TestEndpoints.EventMembersArea(Guid.NewGuid()),
        TestEndpoints.ParticipantRegistration,
    };

    [Theory]
    [MemberData(nameof(ProtectedEndpoints))]
    public async Task ProtectedEndpoint_WithoutToken_Returns401ProblemDetails(string path)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("auth.unauthorized", await ReadCodeAsync(response));
    }

    public static TheoryData<string, string> InvalidUserTokens => new()
    {
        { "signed with an unknown key", TestTokens.User(Guid.NewGuid(), signWithUnknownKey: true) },
        { "expired", TestTokens.User(Guid.NewGuid(), expiresAt: DateTimeOffset.UtcNow.AddMinutes(-5)) },
        { "wrong audience", TestTokens.User(Guid.NewGuid(), configure: c => c["aud"] = "anon") },
        { "wrong issuer", TestTokens.User(Guid.NewGuid(), configure: c => c["iss"] = "https://other.supabase.co/auth/v1") },
        { "anonymous Supabase user", TestTokens.User(Guid.NewGuid(), configure: c => c["is_anonymous"] = true) },
        { "no user id", TestTokens.User(Guid.NewGuid(), configure: c => c["sub"] = "not-a-guid") },
        { "participant token", TestTokens.Participant(Guid.NewGuid(), TestTokens.ParticipantKey) },
    };

    [Theory]
    [MemberData(nameof(InvalidUserTokens))]
    public async Task UserEndpoint_WithAnInvalidToken_Returns401(string because, string token)
    {
        using var client = factory.CreateClient();

        using var response = await SendAsync(client, HttpMethod.Get, TestEndpoints.WhoAmI, token);

        Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, because);
    }

    [Fact]
    public async Task ParticipantToken_GivesAccessOnlyToItsOwnRegistration()
    {
        var registrationId = Guid.NewGuid();
        var issued = factory.Services.GetRequiredService<IParticipantTokenIssuer>().Issue(registrationId);
        using var client = factory.CreateClient();

        using var response = await SendAsync(client, HttpMethod.Get, TestEndpoints.ParticipantRegistration, issued.AccessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(registrationId, body.GetProperty("registrationId").GetGuid());
        Assert.InRange(issued.ExpiresAt - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(29), TimeSpan.FromMinutes(30));
    }

    [Fact]
    public async Task ParticipantToken_SignedWithThePreviousKey_IsStillAccepted()
    {
        using var client = factory.CreateClient();
        var token = TestTokens.Participant(Guid.NewGuid(), TestTokens.PreviousParticipantKey);

        using var response = await SendAsync(client, HttpMethod.Get, TestEndpoints.ParticipantRegistration, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public static TheoryData<string, string> InvalidParticipantTokens => new()
    {
        { "signed with an unknown key", TestTokens.Participant(Guid.NewGuid(), Convert.ToBase64String(new byte[32])) },
        { "another scope", TestTokens.Participant(Guid.NewGuid(), TestTokens.ParticipantKey, scope: "event") },
        { "user token", TestTokens.User(Guid.NewGuid()) },
    };

    [Theory]
    [MemberData(nameof(InvalidParticipantTokens))]
    public async Task ParticipantEndpoint_WithAnInvalidToken_Returns401(string because, string token)
    {
        using var client = factory.CreateClient();

        using var response = await SendAsync(client, HttpMethod.Get, TestEndpoints.ParticipantRegistration, token);

        Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, because);
    }

    [Fact]
    public async Task ParticipantToken_CannotReachUserOrEventEndpoints()
    {
        var token = factory.Services.GetRequiredService<IParticipantTokenIssuer>().Issue(Guid.NewGuid()).AccessToken;
        using var client = factory.CreateClient();

        foreach (var path in new[] { TestEndpoints.WhoAmI, TestEndpoints.EventMembersArea(Guid.NewGuid()), TestEndpoints.AdminPing })
        {
            using var response = await SendAsync(client, HttpMethod.Get, path, token);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task PublicEndpoints_NeedNoToken()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri(TestEndpoints.Ping, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    internal static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string token)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    internal static async Task<string?> ReadCodeAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("code").GetString();
    }
}
