using EventsWorld.Shared.Infrastructure.Auth;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace EventsWorld.Api.Auth;

/// <summary>
/// Signs participant tokens (ADR-0004): 30 minutes, one registration, scope <c>registration</c>.
/// The personal-link exchange endpoint uses it.
/// </summary>
internal sealed class ParticipantTokenIssuer(
    IOptions<ParticipantTokenOptions> options,
    ParticipantSigningKeys signingKeys,
    TimeProvider timeProvider) : IParticipantTokenIssuer
{
    private static readonly JsonWebTokenHandler Handler = new() { SetDefaultTimesOnTokenCreation = false };

    public ParticipantToken Issue(Guid registrationId)
    {
        if (registrationId == Guid.Empty)
        {
            throw new ArgumentException("A registration id is required.", nameof(registrationId));
        }

        var settings = options.Value;
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.AddMinutes(settings.LifetimeMinutes);

        var token = Handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [ParticipantClaims.RegistrationId] = registrationId.ToString(),
                [ParticipantClaims.Scope] = ParticipantClaims.RegistrationScope,
                [JwtRegisteredClaimNames.Jti] = Guid.CreateVersion7().ToString(),
            },
            SigningCredentials = new SigningCredentials(signingKeys.Current, SecurityAlgorithms.HmacSha256),
        });

        return new ParticipantToken(token, expiresAt);
    }
}
