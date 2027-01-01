using EventsWorld.Modules.Files.Application;
using EventsWorld.Modules.Files.Contracts;
using EventsWorld.Modules.Files.Infrastructure.Jobs;
using EventsWorld.Modules.Files.Infrastructure.Persistence;
using EventsWorld.Modules.Files.Infrastructure.Storage;
using EventsWorld.Shared.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace EventsWorld.Modules.Files;

public static class FilesModule
{
    public static IServiceCollection AddFilesModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddModuleDbContext<FilesDbContext>(FilesDbContext.Schema);

        services.AddSingleton<IValidateOptions<R2Options>, R2OptionsValidator>();
        services.AddOptions<R2Options>()
            .Bind(configuration.GetSection(R2Options.Section))
            .ValidateOnStart();

        services.AddSingleton<InMemoryFileStorage>();
        services.AddSingleton<R2FileStorage>();
        services.AddSingleton<IFileStorage>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<R2Options>>().Value;
            return string.Equals(options.Provider?.Trim(), "InMemory", StringComparison.OrdinalIgnoreCase)
                ? sp.GetRequiredService<InMemoryFileStorage>()
                : sp.GetRequiredService<R2FileStorage>();
        });

        services.AddScoped<IFileStore, FileStore>();
        services.AddScoped<IFilesModule, FilesService>();

        services.AddSingleton<FilesRetentionJob>();
        services.AddHostedService(sp => sp.GetRequiredService<FilesRetentionJob>());

        services.AddSingleton<R2HealthCheck>();
        services.AddHealthChecks()
            .AddCheck<R2HealthCheck>(
                R2HealthCheck.CheckName,
                tags: [R2HealthCheck.ReadyTag],
                timeout: TimeSpan.FromSeconds(5));

        return services;
    }
}
