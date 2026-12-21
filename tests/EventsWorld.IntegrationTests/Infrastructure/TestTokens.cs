using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EventsWorld.Shared.Infrastructure.Auth;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace EventsWorld.IntegrationTests.Infrastructure;

/// <summary>
/// A local stand-in for Supabase Auth: an ES256 signing key, its JWKS (served by
/// <see cref="FakeJwksHandler"/>) and helpers that create user and participant tokens.
/// No real Supabase project is needed.
/// </summary>
internal static class TestTokens
{
    public const string SupabaseUrl = "https://test-project.supabase.co";
    public const string Issuer = SupabaseUrl + "/auth/v1";
    public const string KeyId = "test-signing-key";

    /// <summary>Participant keys: the first signs, the second is an older key still accepted.</summary>
    public static readonly string ParticipantKey = Convert.ToBase64String(SHA256.HashData("participant-key-1"u8));
    public static readonly string PreviousParticipantKey = Convert.ToBase64String(SHA256.HashData("participant-key-0"u8));

    private static readonly ECDsa SigningKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private static readonly ECDsa UnknownKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private static readonly JsonWebTokenHandler Handler = new() { SetDefaultTimesOnTokenCreation = false };

    /// <summary>The JWKS document of <see cref="SigningKey"/>, as Supabase publishes it.</summary>
    public static string Jwks
    {
        get
        {
            var parameters = SigningKey.ExportParameters(includePrivateParameters: false);
            return JsonSerializer.Serialize(new
            {
                keys = new[]
                {
                    new
                    {
                        kty = "EC",
                        crv = "P-256",
                        x = Base64UrlEncoder.Encode(parameters.Q.X),
                        y = Base64UrlEncoder.Encode(parameters.Q.Y),
                        kid = KeyId,
                        alg = "ES256",
                        use = "sig",
                    },
                },
            });
        }
    }

    /// <summary>A Supabase access token for a user; override any claim with <paramref name="configure"/>.</summary>
    public static string User(
        Guid userId,
        bool emailVerified = true,
        Action<Dictionary<string, object>>? configure = null,
        bool signWithUnknownKey = false,
        DateTimeOffset? expiresAt = null)
    {
        var now = DateTimeOffset.UtcNow;
        var claims = new Dictionary<string, object>
        {
            ["iss"] = Issuer,
            ["aud"] = "authenticated",
            ["sub"] = userId.ToString(),
            ["email"] = $"user-{userId:N}@example.com",
            ["email_verified"] = emailVerified,
            ["role"] = "authenticated",
            ["is_anonymous"] = false,
            ["iat"] = now.AddMinutes(-1).ToUnixTimeSeconds(),
            ["exp"] = (expiresAt ?? now.AddHours(1)).ToUnixTimeSeconds(),
        };
        configure?.Invoke(claims);

        var key = new ECDsaSecurityKey(signWithUnknownKey ? UnknownKey : SigningKey) { KeyId = KeyId };
        return Handler.CreateToken(new SecurityTokenDescriptor
        {
            Claims = claims,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.EcdsaSha256),
        });
    }

    /// <summary>A participant token signed with <paramref name="base64Key"/>, for tampering tests.</summary>
    public static string Participant(Guid registrationId, string base64Key, string scope = ParticipantClaims.RegistrationScope)
    {
        var now = DateTimeOffset.UtcNow;
        return Handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "eventsworld-api",
            Audience = "eventsworld-participant",
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = now.AddMinutes(30).UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [ParticipantClaims.RegistrationId] = registrationId.ToString(),
                [ParticipantClaims.Scope] = scope,
            },
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Convert.FromBase64String(base64Key)),
                SecurityAlgorithms.HmacSha256),
        });
    }
}

/// <summary>Serves <see cref="TestTokens.Jwks"/> at the Supabase JWKS URL.</summary>
internal sealed class FakeJwksHandler : HttpMessageHandler
{
    public static int Requests;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref Requests);

        var response = request.RequestUri?.AbsoluteUri == $"{TestTokens.Issuer}/.well-known/jwks.json"
            ? new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(TestTokens.Jwks, Encoding.UTF8, "application/json"),
            }
            : new HttpResponseMessage(HttpStatusCode.NotFound);

        return Task.FromResult(response);
    }
}
