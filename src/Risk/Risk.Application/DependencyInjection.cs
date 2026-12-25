using BEX.Risk.Application;
using BEX.Risk.Infrastructure;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BEX.Risk.Application;

/// <summary>
/// Extension methods for registering the Risk Application layer services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the Application layer (use cases, handlers, validators) and delegates
    /// to Infrastructure for data access / external services.
    /// </summary>
    public static IServiceCollection AddRiskApplication(this IServiceCollection services, IConfiguration configuration)
    {
        // Infrastructure (repositories, external services)
        services.AddRiskInfrastructure(configuration);

        // MediatR for CQRS — registers all handlers from the assembly
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));

        // Application use cases / handlers
        services.AddScoped<IRiskService, RiskService>();

        return services;
    }
}
