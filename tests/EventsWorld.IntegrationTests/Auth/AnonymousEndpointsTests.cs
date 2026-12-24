using EventsWorld.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace EventsWorld.IntegrationTests.Auth;

/// <summary>
/// Architecture check of "deny by default" (ADR-0004 §6): every endpoint that allows anonymous
/// callers must be in this list. A new anonymous endpoint fails the test until it is added here,
/// so it is always seen in code review.
/// </summary>
public sealed class AnonymousEndpointsTests(ApiFactory factory, ITestOutputHelper output) : IClassFixture<ApiFactory>
{
    /// <summary>
    /// The approved anonymous endpoints: "METHODS route". OpenAPI and Scalar exist only in
    /// Development (the environment of these tests).
    /// </summary>
    private static readonly string[] ApprovedAnonymousEndpoints =
    [
        // Unknown routes answer 404 instead of 401.
        "ANY {*path:nonfile}",
        "ANY /health/live",
        "ANY /health/ready",
        "GET /openapi/{documentName}.json",
        "GET /scalar/favicon.svg",
        "GET /scalar/scalar.aspnetcore.js",
        "GET /scalar/scalar.js",
        "GET /scalar/{documentName?}",
    ];

    [Fact]
    public void OnlyApprovedEndpoints_AllowAnonymousCallers()
    {
        var anonymous = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(Describe)
            // Endpoints that exist only in the tests.
            .Where(endpoint => !endpoint.Contains("/test/", StringComparison.Ordinal))
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToArray();

        foreach (var endpoint in anonymous)
        {
            output.WriteLine(endpoint);
        }

        Assert.Equal(ApprovedAnonymousEndpoints.Order(StringComparer.Ordinal), anonymous);
    }

    private static string Describe(RouteEndpoint endpoint)
    {
        var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods;
        var verbs = methods is { Count: > 0 } ? string.Join(",", methods.Order(StringComparer.Ordinal)) : "ANY";
        var route = endpoint.RoutePattern.RawText ?? string.Empty;
        return $"{verbs} {(route.StartsWith('/') || route.StartsWith('{') ? route : "/" + route)}";
    }
}
