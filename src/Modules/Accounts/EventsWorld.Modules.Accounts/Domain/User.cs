using EventsWorld.Modules.Accounts.Contracts;

namespace EventsWorld.Modules.Accounts.Domain;

/// <summary>
/// A user with an account (<c>accounts.users</c>). The id is the Supabase user id (<c>sub</c>);
/// there is no foreign key to <c>auth.users</c>, the backend keeps both in sync. The profile is
/// created by the sign-up flow; authentication only reads the global role and the status.
/// </summary>
internal sealed class User
{
    public Guid Id { get; private set; }

    public string FirstNames { get; private set; } = string.Empty;

    public string LastNames { get; private set; } = string.Empty;

    /// <summary>A copy of the Supabase email, refreshed after an email change.</summary>
    public string Email { get; private set; } = string.Empty;

    public DateOnly BirthDate { get; private set; }

    public GlobalRole GlobalRole { get; private set; } = GlobalRole.User;

    public UserStatus Status { get; private set; } = UserStatus.Active;

    public string? SuspensionReason { get; private set; }

    public string Theme { get; private set; } = Themes.System;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    private User()
    {
    }

    internal static class Themes
    {
        public const string Light = "light";
        public const string Dark = "dark";
        public const string System = "system";
    }
}
