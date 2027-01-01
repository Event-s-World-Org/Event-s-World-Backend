using EventsWorld.Modules.Payments.Application;
using EventsWorld.Modules.Payments.Contracts;
using EventsWorld.Modules.Payments.Infrastructure.Persistence;
using EventsWorld.Shared.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EventsWorld.Modules.Payments;

public static class PaymentsModule
{
    public static IServiceCollection AddPaymentsModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddModuleDbContext<PaymentsDbContext>(PaymentsDbContext.Schema);

        services.AddScoped<ILedger, Ledger>();
        services.AddScoped<IPaymentsModule, PaymentsService>();

        return services;
    }
}
