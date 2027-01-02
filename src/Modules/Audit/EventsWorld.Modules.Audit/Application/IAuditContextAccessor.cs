using System.Net;
using EventsWorld.Modules.Audit.Contracts;

namespace EventsWorld.Modules.Audit.Application;

/// <summary>Snapshot of the caller context captured when recording an audit entry.</summary>
internal sealed record AuditRequestContext(AuditActor Actor, IPAddress? ClientIp);

/// <summary>
/// Resolves the current actor and client IP address without coupling <c>Audit.Application</c>
/// to ASP.NET Core's <c>HttpContext</c>.
/// </summary>
internal interface IAuditContextAccessor
{
    AuditRequestContext GetCurrentContext();
}
