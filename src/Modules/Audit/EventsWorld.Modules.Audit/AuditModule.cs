using EventsWorld.Modules.Audit.Application;
using EventsWorld.Modules.Audit.Contracts;
using EventsWorld.Modules.Audit.Infrastructure;
using EventsWorld.Modules.Audit.Infrastructure.Persistence;
using EventsWorld.Shared.Infrastructure.Persistence;
using EventsWorld.Shared.Kernel.CQRS;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EventsWorld.Modules.Audit;

public static class AuditModule
{
    public static IServiceCollection AddAuditModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddModuleDbContext<AuditDbContext>(AuditDbContext.Schema);
        services.AddHttpContextAccessor();

        services.AddScoped<IAuditContextAccessor, HttpAuditContextAccessor>();
        services.AddScoped<IAuditLogStore, AuditLogStore>();
        services.AddScoped<IAuditLog, AuditLogService>();
        services.AddScoped<IQueryHandler<GetAuditLogsQuery, AuditLogPage>, GetAuditLogsQueryHandler>();

        return services;
    }
}
