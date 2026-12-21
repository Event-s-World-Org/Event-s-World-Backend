using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;

namespace EventsWorld.Modules.Events.Contracts;

/// <summary>
/// Requires a role in the event whose id is the <c>eventId</c> route value. Without a role, any
/// member of the event passes. Non-members get 403, whether or not the event exists.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Delegate, AllowMultiple = true)]
public sealed class RequireEventRoleAttribute(EventRole role) : Attribute, IAuthorizationRequirementData
{
    public EventRole Role { get; } = role;

    /// <summary>
    /// Lets a Super Admin read (GET or HEAD) without being a member, for read-only dashboards.
    /// Super Admins never pass on any other method.
    /// </summary>
    public bool AllowSuperAdminRead { get; init; }

    public IEnumerable<IAuthorizationRequirement> GetRequirements()
    {
        yield return new EventRoleRequirement(Role, AllowSuperAdminRead);
    }
}

/// <summary>The authorization requirement behind <see cref="RequireEventRoleAttribute"/>.</summary>
/// <param name="MinimumRole">The lowest role that passes, or null for any member.</param>
/// <param name="AllowSuperAdminRead">Super Admins pass on GET and HEAD.</param>
public sealed record EventRoleRequirement(EventRole? MinimumRole, bool AllowSuperAdminRead) : IAuthorizationRequirement;

public static class EventAuthorizationEndpointExtensions
{
    /// <summary>Requires a role in the route's event (see <see cref="RequireEventRoleAttribute"/>).</summary>
    public static TBuilder RequireEventRole<TBuilder>(
        this TBuilder builder,
        EventRole role,
        bool allowSuperAdminRead = false)
        where TBuilder : IEndpointConventionBuilder =>
        builder
            .RequireAuthorization()
            .WithMetadata(new RequireEventRoleAttribute(role) { AllowSuperAdminRead = allowSuperAdminRead });

    /// <summary>
    /// Requires the user to be a member of the route's event, with any role. The host applies it to
    /// the whole <c>/events/{eventId}</c> group, so a forgotten check never opens an event to everyone.
    /// </summary>
    public static TBuilder RequireEventMembership<TBuilder>(this TBuilder builder, bool allowSuperAdminRead = true)
        where TBuilder : IEndpointConventionBuilder =>
        // Requirement metadata, not a policy object: an AuthorizationPolicy in the metadata would
        // replace the default policy (and with it the user authentication scheme).
        builder
            .RequireAuthorization()
            .WithMetadata(new EventMembershipRequirementData(allowSuperAdminRead));

    private sealed class EventMembershipRequirementData(bool allowSuperAdminRead) : IAuthorizationRequirementData
    {
        public IEnumerable<IAuthorizationRequirement> GetRequirements()
        {
            yield return new EventRoleRequirement(null, allowSuperAdminRead);
        }
    }
}
