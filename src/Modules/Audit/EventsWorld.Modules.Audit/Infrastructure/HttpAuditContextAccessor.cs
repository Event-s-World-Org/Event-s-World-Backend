using EventsWorld.Modules.Accounts.Contracts;
using EventsWorld.Modules.Audit.Application;
using EventsWorld.Modules.Audit.Contracts;
using EventsWorld.Shared.Infrastructure.Auth;
using Microsoft.AspNetCore.Http;

namespace EventsWorld.Modules.Audit.Infrastructure;

/// <summary>
/// Resolves the current actor from <see cref="ICurrentUser"/>, the participant token, or falls back to
/// <see cref="AuditActor.System"/>, and reads the client IP from the active <see cref="HttpContext"/>.
/// </summary>
internal sealed class HttpAuditContextAccessor(
    IHttpContextAccessor httpContextAccessor,
    ICurrentUser currentUser) : IAuditContextAccessor
{
    public AuditRequestContext GetCurrentContext()
    {
        var httpContext = httpContextAccessor.HttpContext;
        var clientIp = httpContext?.Connection.RemoteIpAddress;

        if (currentUser.IsAuthenticated)
        {
            return new AuditRequestContext(AuditActor.User(currentUser.UserId), clientIp);
        }

        if (httpContext?.User.Identities.Any(identity =>
                identity.IsAuthenticated
                && string.Equals(identity.AuthenticationType, AuthSchemes.Participant, StringComparison.Ordinal)) == true)
        {
            var registrationId = httpContext.User.GetParticipantRegistrationId();
            return new AuditRequestContext(AuditActor.Participant(registrationId), clientIp);
        }

        return new AuditRequestContext(AuditActor.System, clientIp);
    }
}
