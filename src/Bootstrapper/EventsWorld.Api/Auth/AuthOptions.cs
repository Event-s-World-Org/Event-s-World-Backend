using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace EventsWorld.Api.Auth;

/// <summary>Supabase Auth settings (<c>Auth:Supabase</c>).</summary>
public sealed class SupabaseAuthOptions
{
    public const string Section = "Auth:Supabase";

    /// <summary>The named HttpClient that downloads the JWKS (tests replace its handler).</summary>
    public const string JwksHttpClient = "SupabaseJwks";

    /// <summary>The project URL, e.g. <c>https://abcd1234.supabase.co</c>.</summary>
    public string? Url { get; set; }

    /// <summary>The audience of user access tokens.</summary>
    public string Audience { get; set; } = "authenticated";

    public string Issuer => $"{Url?.TrimEnd('/')}/auth/v1";

    /// <summary>The project's public signing keys (asymmetric keys, no shared secret).</summary>
    public string JwksUrl => $"{Issuer}/.well-known/jwks.json";
}

/// <summary>Participant token settings (<c>Auth:Participant</c>).</summary>
public sealed class ParticipantTokenOptions
{
    public const string Section = "Auth:Participant";

    public const int MinimumKeyBytes = 32;

    /// <summary>
    /// Base64 HMAC keys of at least 32 bytes. The first one signs new tokens; all of them validate,
    /// so a key can be rotated by adding the new one first and removing the old one 30 minutes later.
    /// </summary>
    public string[] SigningKeys { get; set; } = [];

    public string Issuer { get; set; } = "eventsworld-api";

    public string Audience { get; set; } = "eventsworld-participant";

    public int LifetimeMinutes { get; set; } = 30;
}

/// <summary>Fails at startup, outside Development, when authentication is not configured.</summary>
internal sealed class SupabaseAuthOptionsValidator(IHostEnvironment environment) : IValidateOptions<SupabaseAuthOptions>
{
    public ValidateOptionsResult Validate(string? name, SupabaseAuthOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (string.IsNullOrWhiteSpace(options.Url))
        {
            return environment.IsDevelopment()
                ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail("Auth:Supabase:Url must be configured.");
        }

        return Uri.TryCreate(options.Url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || environment.IsDevelopment())
                ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail("Auth:Supabase:Url must be an absolute https URL.");
    }
}

internal sealed class ParticipantTokenOptionsValidator(IHostEnvironment environment) : IValidateOptions<ParticipantTokenOptions>
{
    public ValidateOptionsResult Validate(string? name, ParticipantTokenOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.LifetimeMinutes is < 1 or > 60)
        {
            return ValidateOptionsResult.Fail("Auth:Participant:LifetimeMinutes must be between 1 and 60.");
        }

        // Blank entries (unset environment variables) are ignored.
        var keys = options.SigningKeys.Where(key => !string.IsNullOrWhiteSpace(key)).ToArray();
        if (keys.Length == 0)
        {
            // Development gets a random key per run (see ParticipantSigningKeys).
            return environment.IsDevelopment()
                ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail("Auth:Participant:SigningKeys must contain at least one key.");
        }

        foreach (var key in keys)
        {
            if (ParticipantSigningKeys.TryDecode(key) is not { Length: >= ParticipantTokenOptions.MinimumKeyBytes })
            {
                return ValidateOptionsResult.Fail(
                    $"Every Auth:Participant:SigningKeys entry must be base64 of at least {ParticipantTokenOptions.MinimumKeyBytes} bytes.");
            }
        }

        return ValidateOptionsResult.Success;
    }
}

/// <summary>The participant signing keys, with a stable key id (<c>kid</c>) each.</summary>
internal sealed class ParticipantSigningKeys
{
    public ParticipantSigningKeys(IOptions<ParticipantTokenOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var keys = options.Value.SigningKeys
            .Select(TryDecode)
            .OfType<byte[]>()
            .Where(bytes => bytes.Length >= ParticipantTokenOptions.MinimumKeyBytes)
            .ToList();

        // Only reachable in Development (the validator requires keys elsewhere): tokens are valid
        // until the API restarts.
        if (keys.Count == 0)
        {
            keys.Add(RandomNumberGenerator.GetBytes(ParticipantTokenOptions.MinimumKeyBytes));
        }

        All = keys.Select(bytes => new SymmetricSecurityKey(bytes) { KeyId = KeyIdOf(bytes) }).ToArray();
    }

    /// <summary>The key that signs new tokens.</summary>
    public SymmetricSecurityKey Current => All[0];

    /// <summary>Every key that validates tokens.</summary>
    public IReadOnlyList<SymmetricSecurityKey> All { get; }

    internal static byte[]? TryDecode(string? base64)
    {
        if (string.IsNullOrWhiteSpace(base64))
        {
            return null;
        }

        try
        {
            return Convert.FromBase64String(base64.Trim());
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static string KeyIdOf(byte[] key) => Convert.ToHexString(SHA256.HashData(key))[..16].ToLowerInvariant();
}
