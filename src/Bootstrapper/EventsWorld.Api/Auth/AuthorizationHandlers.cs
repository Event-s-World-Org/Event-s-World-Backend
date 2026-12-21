using EventsWorld.Modules.Accounts.Contracts;
using EventsWorld.Modules.Events.Contracts;
using EventsWorld.Shared.Infrastructure.Api;
using EventsWorld.Shared.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Mvc;

namespace EventsWorld.Api.Auth;

/// <summary>Every authenticated endpoint: the account must not be suspended.</summary>
internal sealed class ActiveUserRequirement : IAuthorizationRequirement;

/// <summary>Admin endpoints: the account must have the <c>super_admin</c> global role.</summary>
internal sealed class SuperAdminRequirement : IAuthorizationRequirement;

/// <summary>
/// Passes for users with a profile that is not suspended, and for users who have not created their
/// profile yet (the sign-up flow needs them). Suspended users fail with <c>accounts.suspended</c>.
/// </summary>
internal sealed class ActiveUserAuthorizationHandler(ICurrentUser currentUser) : AuthorizationHandler<ActiveUserRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ActiveUserRequirement requirement)
    {
        if (!currentUser.IsAuthenticated)
        {
            return;
        }

        var access = await currentUser.GetAccessAsync().ConfigureAwait(false);
        if (access?.IsSuspended == true)
        {
            context.Fail(new AuthorizationFailureReason(this, AuthProblemCodes.Suspended));
            return;
        }

        context.Succeed(requirement);
    }
}

internal sealed class SuperAdminAuthorizationHandler(ICurrentUser currentUser) : AuthorizationHandler<SuperAdminRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, SuperAdminRequirement requirement)
    {
        if (!currentUser.IsAuthenticated)
        {
            return;
        }

        var access = await currentUser.GetAccessAsync().ConfigureAwait(false);
        if (access?.IsSuperAdmin == true)
        {
            context.Succeed(requirement);
        }
    }
}

/// <summary>
/// Resource-based check of <c>[RequireEventRole]</c> (ADR-0004): reads <c>eventId</c> from the route
/// and the user's role from <c>events.event_members</c> through <see cref="IEventsModule"/>.
/// </summary>
internal sealed class EventRoleAuthorizationHandler(
    ICurrentUser currentUser,
    IEventsModule eventsModule) : AuthorizationHandler<EventRoleRequirement>
{
    public const string EventIdRouteValue = "eventId";

    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, EventRoleRequirement requirement)
    {
        if (!currentUser.IsAuthenticated
            || context.Resource is not HttpContext httpContext
            || !Guid.TryParse(httpContext.Request.RouteValues[EventIdRouteValue]?.ToString(), out var eventId))
        {
            return;
        }

        var role = await eventsModule
            .GetMemberRoleAsync(eventId, currentUser.UserId, httpContext.RequestAborted)
            .ConfigureAwait(false);

        if (role is { } memberRole && (requirement.MinimumRole is null || memberRole >= requirement.MinimumRole))
        {
            context.Succeed(requirement);
            return;
        }

        // Super Admins may read event dashboards (FR-06.2), never change anything.
        if (requirement.AllowSuperAdminRead
            && (HttpMethods.IsGet(httpContext.Request.Method) || HttpMethods.IsHead(httpContext.Request.Method)))
        {
            var access = await currentUser.GetAccessAsync(httpContext.RequestAborted).ConfigureAwait(false);
            if (access?.IsSuperAdmin == true)
            {
                context.Succeed(requirement);
            }
        }
    }
}

/// <summary>
/// Answers a suspended account with 403 and the code <c>accounts.suspended</c>, so the frontend can
/// show its message. Every other result keeps the default behaviour (401/403 as ProblemDetails).
/// </summary>
internal sealed class ProblemDetailsAuthorizationResultHandler(IProblemDetailsService problemDetails) : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(authorizeResult);

        var suspended = authorizeResult.Forbidden
            && authorizeResult.AuthorizationFailure?.FailureReasons.Any(reason => reason.Message == AuthProblemCodes.Suspended) == true;

        if (!suspended)
        {
            await _default.HandleAsync(next, context, policy, authorizeResult).ConfigureAwait(false);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await problemDetails.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Detail = "The account is suspended.",
                Extensions = { [ProblemCodes.ExtensionName] = AuthProblemCodes.Suspended },
            },
        }).ConfigureAwait(false);
    }
}
