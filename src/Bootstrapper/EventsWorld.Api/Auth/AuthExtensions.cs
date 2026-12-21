using EventsWorld.Modules.Events.Contracts;
using EventsWorld.Shared.Infrastructure.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace EventsWorld.Api.Auth;

/// <summary>Authentication and two-level authorization (ADR-0004).</summary>
public static class AuthExtensions
{
    public static IServiceCollection AddApiAuth(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<SupabaseAuthOptions>()
            .Bind(configuration.GetSection(SupabaseAuthOptions.Section))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<SupabaseAuthOptions>, SupabaseAuthOptionsValidator>();

        services.AddOptions<ParticipantTokenOptions>()
            .Bind(configuration.GetSection(ParticipantTokenOptions.Section))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<ParticipantTokenOptions>, ParticipantTokenOptionsValidator>();

        services.AddHttpClient(SupabaseAuthOptions.JwksHttpClient, client => client.Timeout = TimeSpan.FromSeconds(10));
        services.AddSingleton<ParticipantSigningKeys>();
        services.AddSingleton<IParticipantTokenIssuer, ParticipantTokenIssuer>();
        services.AddSingleton<IConfigureOptions<JwtBearerOptions>, SupabaseJwtBearerSetup>();
        services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ParticipantJwtBearerSetup>();

        // No default authenticate scheme: each policy names its scheme, so a participant token is
        // never tried as a user token and the other way round.
        services.AddAuthentication(options =>
            {
                options.DefaultChallengeScheme = AuthSchemes.Supabase;
                options.DefaultForbidScheme = AuthSchemes.Supabase;
            })
            .AddJwtBearer(AuthSchemes.Supabase, _ => { })
            .AddJwtBearer(AuthSchemes.Participant, _ => { });

        var authenticatedUser = new AuthorizationPolicyBuilder(AuthSchemes.Supabase)
            .RequireAuthenticatedUser()
            .AddRequirements(new ActiveUserRequirement())
            .Build();

        services.AddAuthorizationBuilder()
            // Deny by default: every endpoint needs an active user unless it says [AllowAnonymous].
            .SetDefaultPolicy(authenticatedUser)
            .SetFallbackPolicy(authenticatedUser)
            .AddPolicy(AuthPolicies.SuperAdmin, policy => policy
                .Combine(authenticatedUser)
                .AddRequirements(new SuperAdminRequirement()))
            .AddPolicy(AuthPolicies.Participant, policy => policy
                .AddAuthenticationSchemes(AuthSchemes.Participant)
                .RequireAuthenticatedUser()
                .RequireClaim(ParticipantClaims.Scope, ParticipantClaims.RegistrationScope));

        services.AddScoped<IAuthorizationHandler, ActiveUserAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, SuperAdminAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, EventRoleAuthorizationHandler>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, ProblemDetailsAuthorizationResultHandler>();

        return services;
    }

    /// <summary>The policies of the route groups (backend.md §4).</summary>
    internal static void ApplyGroupPolicies(
        RouteGroupBuilder publicGroup,
        RouteGroupBuilder participant,
        RouteGroupBuilder me,
        RouteGroupBuilder eventGroup,
        RouteGroupBuilder admin)
    {
        publicGroup.AllowAnonymous();
        participant.RequireAuthorization(AuthPolicies.Participant);
        me.RequireAuthorization();
        eventGroup.RequireEventMembership();
        admin.RequireAuthorization(AuthPolicies.SuperAdmin);
    }
}
