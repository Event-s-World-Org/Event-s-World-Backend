using System.Security.Claims;
using EventsWorld.Modules.Accounts.Contracts;
using EventsWorld.Modules.Events.Contracts;
using EventsWorld.Shared.Infrastructure.Api;
using EventsWorld.Shared.Infrastructure.Auth;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EventsWorld.IntegrationTests.Infrastructure;

/// <summary>
/// Endpoints that exist only in the tests, mapped into the real <c>/api/v1</c> groups so they go
/// through the same pipeline (rate limit, authentication, authorization, validation, errors) as
/// module endpoints.
/// </summary>
internal sealed class TestEndpoints : IApiEndpoints
{
    public const string Ping = "/api/v1/public/test/ping";
    public const string Echo = "/api/v1/public/test/echo";
    public const string Crash = "/api/v1/public/test/crash";
    public const string CrashMessage = "Simulated crash for the exception tests.";
    public const string WhoAmI = "/api/v1/me/test/whoami";
    public const string AdminPing = "/api/v1/admin/test/ping";
    public const string ParticipantRegistration = "/api/v1/participant/test/registration";
    public const string RootProtected = "/api/v1/test/protected";

    public static string EventMembersArea(Guid eventId) => $"/api/v1/events/{eventId}/test/members";

    public static string EventOrganizerOnly(Guid eventId) => $"/api/v1/events/{eventId}/test/organizer";

    public static string EventDashboard(Guid eventId) => $"/api/v1/events/{eventId}/test/dashboard";

    public void MapEndpoints(ApiGroups groups)
    {
        var test = groups.Public.MapGroup("/test");

        test.MapGet("/ping", () => TypedResults.Ok(new { message = "pong" }));

        test.MapPost("/echo", (EchoRequest request) => TypedResults.Ok(request))
            .WithRequestValidation<EchoRequest>();

        test.MapGet("/crash", IResult () => throw new InvalidOperationException(CrashMessage));

        groups.Me.MapGet("/test/whoami", async (ICurrentUser user, CancellationToken cancellationToken) =>
        {
            var access = await user.GetAccessAsync(cancellationToken);
            return TypedResults.Ok(new
            {
                userId = user.UserId,
                email = user.Email,
                emailVerified = user.EmailVerified,
                globalRole = access?.GlobalRole.ToString(),
                status = access?.Status.ToString(),
            });
        });

        groups.Admin.MapGet("/test/ping", () => TypedResults.Ok(new { message = "admin" }));

        groups.Participant.MapGet("/test/registration", (ClaimsPrincipal principal) =>
            TypedResults.Ok(new { registrationId = principal.GetParticipantRegistrationId() }));

        // No group policy: protected by the fallback policy.
        groups.V1.MapGet("/test/protected", () => TypedResults.Ok(new { message = "protected" }));

        var eventTest = groups.Event.MapGroup("/test");
        eventTest.MapGet("/members", () => TypedResults.Ok(new { area = "members" }));
        eventTest.MapGet("/organizer", () => TypedResults.Ok(new { area = "organizer" }))
            .RequireEventRole(EventRole.Organizer);
        eventTest.MapGet("/dashboard", () => TypedResults.Ok(new { area = "dashboard" }))
            .RequireEventRole(EventRole.Organizer, allowSuperAdminRead: true);
        eventTest.MapPost("/dashboard", () => TypedResults.Ok(new { area = "dashboard-write" }))
            .RequireEventRole(EventRole.Organizer, allowSuperAdminRead: true);
    }
}

public sealed record EchoRequest(string Name, string Email);

internal sealed class EchoRequestValidator : AbstractValidator<EchoRequest>
{
    public EchoRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty();
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
    }
}
