using EventsWorld.Modules.Accounts.Contracts;
using EventsWorld.Modules.Accounts.Infrastructure.Auth;
using EventsWorld.Modules.Accounts.Infrastructure.Persistence;
using EventsWorld.Shared.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EventsWorld.Modules.Accounts;

public static class AccountsModule
{
    public static IServiceCollection AddAccountsModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddModuleDbContext<AccountsDbContext>(AccountsDbContext.Schema);

        // Global role and status of the current user (ADR-0004).
        services.AddHttpContextAccessor();
        services.TryAddSingleton(TimeProvider.System);
        services.Configure<UserAccessOptions>(configuration.GetSection(UserAccessOptions.Section));
        services.AddSingleton<UserAccessCache>();
        services.AddScoped<ICurrentUser, CurrentUser>();

        return services;
    }
}
