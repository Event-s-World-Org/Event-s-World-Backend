using System.Security.Claims;
using EventsWorld.Modules.Accounts.Contracts;
using EventsWorld.Shared.Infrastructure.Auth;
using Microsoft.AspNetCore.Http;

namespace EventsWorld.Modules.Accounts.Infrastructure.Auth;

/// <summary>
/// Request-scoped <see cref="ICurrentUser"/>: identity from the Supabase token, global role and
/// status from <c>accounts.users</c> (ADR-0004).
/// </summary>
internal sealed class CurrentUser(IHttpContextAccessor httpContextAccessor, UserAccessCache accessCache) : ICurrentUser
{
    private const string SubjectClaim = "sub";
    private const string EmailClaim = "email";
    private const string EmailVerifiedClaim = "email_verified";

    private Task<UserAccess?>? _access;

    public bool IsAuthenticated => Identity is not null && TryGetUserId(out _);

    public Guid UserId => TryGetUserId(out var userId)
        ? userId
        : throw new InvalidOperationException("The request is not authenticated with a Supabase access token.");

    public string? Email => Identity?.FindFirst(EmailClaim)?.Value;

    public bool EmailVerified =>
        bool.TryParse(Identity?.FindFirst(EmailVerifiedClaim)?.Value, out var verified) && verified;

    public Task<UserAccess?> GetAccessAsync(CancellationToken cancellationToken = default)
    {
        if (!TryGetUserId(out var userId))
        {
            return Task.FromResult<UserAccess?>(null);
        }

        // Several authorization handlers may ask in the same request: read once.
        return _access ??= accessCache.GetAsync(userId, cancellationToken);
    }

    /// <summary>The identity created by the Supabase scheme (a participant token is not a user).</summary>
    private ClaimsIdentity? Identity =>
        httpContextAccessor.HttpContext?.User.Identities.FirstOrDefault(identity =>
            identity.IsAuthenticated
            && string.Equals(identity.AuthenticationType, AuthSchemes.Supabase, StringComparison.Ordinal));

    private bool TryGetUserId(out Guid userId)
    {
        userId = Guid.Empty;
        return Guid.TryParse(Identity?.FindFirst(SubjectClaim)?.Value, out userId);
    }
}
