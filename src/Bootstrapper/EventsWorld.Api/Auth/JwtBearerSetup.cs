using EventsWorld.Shared.Infrastructure.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace EventsWorld.Api.Auth;

/// <summary>
/// Validates Supabase access tokens with the project's JWKS (ADR-0004). Keys are cached and
/// refreshed when a token arrives with an unknown key id, so Supabase key rotation needs no deploy.
/// </summary>
internal sealed class SupabaseJwtBearerSetup(
    IOptions<SupabaseAuthOptions> supabaseOptions,
    IHttpClientFactory httpClientFactory) : IConfigureNamedOptions<JwtBearerOptions>
{
    public void Configure(string? name, JwtBearerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (name != AuthSchemes.Supabase)
        {
            return;
        }

        var supabase = supabaseOptions.Value;
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            AuthenticationType = AuthSchemes.Supabase,
            ValidIssuer = supabase.Issuer,
            ValidAudience = supabase.Audience,
            ValidAlgorithms = [SecurityAlgorithms.EcdsaSha256, SecurityAlgorithms.RsaSha256],
            RequireSignedTokens = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "sub",
            RoleClaimType = "role",
        };

        if (string.IsNullOrWhiteSpace(supabase.Url))
        {
            // Development without a Supabase project: no keys, so every user token is rejected.
            options.Configuration = new OpenIdConnectConfiguration();
        }
        else
        {
            var retriever = new HttpDocumentRetriever(httpClientFactory.CreateClient(SupabaseAuthOptions.JwksHttpClient))
            {
                RequireHttps = supabase.JwksUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase),
            };

            options.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
                supabase.JwksUrl,
                new JwksConfigurationRetriever(supabase.Issuer),
                retriever)
            {
                AutomaticRefreshInterval = TimeSpan.FromHours(1),
                RefreshInterval = TimeSpan.FromMinutes(1),
            };
        }

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                var principal = context.Principal;
                if (!Guid.TryParse(principal?.FindFirst("sub")?.Value, out _))
                {
                    context.Fail("The token has no user id.");
                }
                else if (string.Equals(principal.FindFirst("is_anonymous")?.Value, "true", StringComparison.OrdinalIgnoreCase))
                {
                    // Supabase anonymous sign-ins are not used (ADR-0004).
                    context.Fail("Anonymous Supabase users are not accepted.");
                }

                return Task.CompletedTask;
            },
        };
    }

    public void Configure(JwtBearerOptions options) => Configure(Options.DefaultName, options);

    /// <summary>Reads a plain JWKS document (Supabase does not need the full OpenID discovery).</summary>
    private sealed class JwksConfigurationRetriever(string issuer) : IConfigurationRetriever<OpenIdConnectConfiguration>
    {
        public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(
            string address,
            IDocumentRetriever retriever,
            CancellationToken cancel)
        {
            var json = await retriever.GetDocumentAsync(address, cancel).ConfigureAwait(false);
            var keySet = new JsonWebKeySet(json);
            var configuration = new OpenIdConnectConfiguration { Issuer = issuer, JwksUri = address };

            foreach (var key in keySet.GetSigningKeys())
            {
                configuration.SigningKeys.Add(key);
            }

            return configuration;
        }
    }
}

/// <summary>Validates the participant tokens this API issues.</summary>
internal sealed class ParticipantJwtBearerSetup(
    IOptions<ParticipantTokenOptions> participantOptions,
    ParticipantSigningKeys signingKeys) : IConfigureNamedOptions<JwtBearerOptions>
{
    public void Configure(string? name, JwtBearerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (name != AuthSchemes.Participant)
        {
            return;
        }

        var participant = participantOptions.Value;
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            AuthenticationType = AuthSchemes.Participant,
            ValidIssuer = participant.Issuer,
            ValidAudience = participant.Audience,
            IssuerSigningKeys = signingKeys.All,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            RequireSignedTokens = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
        };

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                var principal = context.Principal;
                if (!Guid.TryParse(principal?.FindFirst(ParticipantClaims.RegistrationId)?.Value, out _)
                    || principal.FindFirst(ParticipantClaims.Scope)?.Value != ParticipantClaims.RegistrationScope)
                {
                    context.Fail("The participant token has no registration scope.");
                }

                return Task.CompletedTask;
            },
        };
    }

    public void Configure(JwtBearerOptions options) => Configure(Options.DefaultName, options);
}
