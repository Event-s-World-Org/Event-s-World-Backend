namespace EventsWorld.Modules.Accounts.Contracts;

/// <summary>
/// The user with an account behind the current request, authenticated by a Supabase access token.
/// The global role and status come from <c>accounts.users</c>, not from the token, so a suspension
/// or a role change applies within a few seconds instead of when the token expires.
/// </summary>
public interface ICurrentUser
{
    /// <summary>True when the request carries a valid Supabase access token.</summary>
    bool IsAuthenticated { get; }

    /// <summary>The Supabase user id (<c>sub</c>), which is also <c>accounts.users.id</c>.</summary>
    /// <exception cref="InvalidOperationException">The request is not authenticated.</exception>
    Guid UserId { get; }

    /// <summary>The email in the token, or null.</summary>
    string? Email { get; }

    /// <summary>
    /// The <c>email_verified</c> claim added by the Supabase Custom Access Token Hook.
    /// False when the claim is missing.
    /// </summary>
    bool EmailVerified { get; }

    /// <summary>
    /// The global role and status from <c>accounts.users</c>, cached for a few seconds.
    /// Null when the request is not authenticated or the user has no profile yet.
    /// </summary>
    Task<UserAccess?> GetAccessAsync(CancellationToken cancellationToken = default);
}

/// <summary>What the platform lets a user do, read from <c>accounts.users</c>.</summary>
public sealed record UserAccess(GlobalRole GlobalRole, UserStatus Status)
{
    public bool IsSuspended => Status == UserStatus.Suspended;

    public bool IsSuperAdmin => GlobalRole == GlobalRole.SuperAdmin && Status == UserStatus.Active;
}

/// <summary>The role of an account on the whole platform (<c>accounts.users.global_role</c>).</summary>
public enum GlobalRole
{
    User = 0,
    SuperAdmin = 1,
}

/// <summary>The state of an account (<c>accounts.users.status</c>).</summary>
public enum UserStatus
{
    Active = 0,
    Suspended = 1,
}
