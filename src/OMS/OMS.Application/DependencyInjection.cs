using BEX.OMS.Application;
using BEX.OMS.Domain;
using BEX.OMS.Infrastructure;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BEX.OMS.Application;

/// <summary>
/// Extension methods for registering the OMS Application layer services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the Application layer (use cases, handlers, validators) and delegates
    /// to Infrastructure for data access / external services.
    /// </summary>
    public static IServiceCollection AddOmsApplication(this IServiceCollection services, IConfiguration configuration)
    {
        // Infrastructure (repositories, external services)
        services.AddOmsInfrastructure(configuration);

        // MediatR for CQRS — registers all handlers from the assembly
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));

        // FIX connectivity (Phase 3 Third-party GA)
        services.AddScoped<IFixApplicationService, FixApplicationService>();
        services.AddScoped<IFixMessageRepository, FixMessageRepository>();

        // Application use cases / handlers
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IExecutionReportService, ExecutionReportService>();
        services.AddScoped<IClientService, ClientService>();

        return services;
    }
}