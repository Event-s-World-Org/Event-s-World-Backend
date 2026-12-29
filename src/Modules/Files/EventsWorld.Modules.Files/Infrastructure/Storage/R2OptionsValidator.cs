using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace EventsWorld.Modules.Files.Infrastructure.Storage;

/// <summary>
/// Validates <see cref="R2Options"/> on application startup so non-development environments
/// fail fast when R2 credentials, buckets or CDN URL are missing or misconfigured.
/// </summary>
internal sealed class R2OptionsValidator(IHostEnvironment environment) : IValidateOptions<R2Options>
{
    public ValidateOptionsResult Validate(string? name, R2Options options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var provider = options.Provider?.Trim() ?? string.Empty;

        if (string.Equals(provider, "InMemory", StringComparison.OrdinalIgnoreCase))
        {
            if (!environment.IsDevelopment())
            {
                return ValidateOptionsResult.Fail(
                    "Files:R2:Provider 'InMemory' is only permitted in the Development environment.");
            }

            return ValidateOptionsResult.Success;
        }

        if (!string.Equals(provider, "R2", StringComparison.OrdinalIgnoreCase))
        {
            return ValidateOptionsResult.Fail(
                $"Unsupported Files:R2:Provider '{options.Provider}'. Expected 'R2' or 'InMemory'.");
        }

        if (string.IsNullOrWhiteSpace(options.ServiceUrl) || !Uri.TryCreate(options.ServiceUrl, UriKind.Absolute, out _))
        {
            return ValidateOptionsResult.Fail("Files:R2:ServiceUrl must be a valid absolute URL.");
        }

        if (string.IsNullOrWhiteSpace(options.AccessKeyId))
        {
            return ValidateOptionsResult.Fail("Files:R2:AccessKeyId must be configured when Provider is 'R2'.");
        }

        if (string.IsNullOrWhiteSpace(options.SecretAccessKey))
        {
            return ValidateOptionsResult.Fail("Files:R2:SecretAccessKey must be configured when Provider is 'R2'.");
        }

        if (string.IsNullOrWhiteSpace(options.PublicBucket))
        {
            return ValidateOptionsResult.Fail("Files:R2:PublicBucket must be configured.");
        }

        if (string.IsNullOrWhiteSpace(options.PrivateBucket))
        {
            return ValidateOptionsResult.Fail("Files:R2:PrivateBucket must be configured.");
        }

        if (string.Equals(options.PublicBucket.Trim(), options.PrivateBucket.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return ValidateOptionsResult.Fail("Files:R2:PublicBucket and Files:R2:PrivateBucket must be different buckets.");
        }

        if (string.IsNullOrWhiteSpace(options.PublicCdnBaseUrl) || !Uri.TryCreate(options.PublicCdnBaseUrl, UriKind.Absolute, out _))
        {
            return ValidateOptionsResult.Fail("Files:R2:PublicCdnBaseUrl must be a valid absolute URL.");
        }

        return ValidateOptionsResult.Success;
    }
}
