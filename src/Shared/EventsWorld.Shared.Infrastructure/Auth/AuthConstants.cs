using System.Security.Claims;

namespace EventsWorld.Shared.Infrastructure.Auth;

/// <summary>The two ways a caller authenticates (ADR-0004).</summary>
public static class AuthSchemes
{
    /// <summary>Users with an account: Supabase access tokens, validated with the project's JWKS.</summary>
    public const string Supabase = "Supabase";

    /// <summary>Participants without an account: short-lived tokens signed by this API.</summary>
    public const string Participant = "Participant";
}

/// <summary>Named authorization policies.</summary>
public static class AuthPolicies
{
    /// <summary>An active user with the <c>super_admin</c> global role.</summary>
    public const string SuperAdmin = "SuperAdmin";

    /// <summary>A participant token for one registration.</summary>
    public const string Participant = "Participant";
}

/// <summary>Claims of the participant token.</summary>
public static class ParticipantClaims
{
    public const string RegistrationId = "registration_id";
    public const string Scope = "scope";
    public const string RegistrationScope = "registration";
}

/// <summary>Problem <c>code</c> for authorization failures that need their own message.</summary>
public static class AuthProblemCodes
{
    public const string Suspended = "accounts.suspended";
}

/// <summary>Issues the participant token after the personal-link exchange.</summary>
public interface IParticipantTokenIssuer
{
    /// <summary>A token that grants access to one registration for a short time (30 minutes).</summary>
    ParticipantToken Issue(Guid registrationId);
}

/// <summary>A signed participant token and when it stops being valid.</summary>
public sealed record ParticipantToken(string AccessToken, DateTimeOffset ExpiresAt);

public static class ParticipantPrincipalExtensions
{
    /// <summary>
    /// The only registration a participant token gives access to. Participant endpoints take the
    /// registration from here, never from the route or the body.
    /// </summary>
    /// <exception cref="InvalidOperationException">The principal is not a participant.</exception>
    public static Guid GetParticipantRegistrationId(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        var identity = principal.Identities.FirstOrDefault(i =>
            i.IsAuthenticated && string.Equals(i.AuthenticationType, AuthSchemes.Participant, StringComparison.Ordinal));

        return identity is not null
            && Guid.TryParse(identity.FindFirst(ParticipantClaims.RegistrationId)?.Value, out var registrationId)
                ? registrationId
                : throw new InvalidOperationException("The request is not authenticated with a participant token.");
    }
}
