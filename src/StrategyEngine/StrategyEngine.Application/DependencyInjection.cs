using BEX.StrategyEngine.Domain;
using BEX.StrategyEngine.Infrastructure;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BEX.StrategyEngine.Application;

/// <summary>
/// Extension methods for registering the StrategyEngine Application layer services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the Application layer (use cases, handlers, validators) and delegates
    /// to Infrastructure for data access / external services.
    /// </summary>
    public static IServiceCollection AddStrategyEngineApplication(this IServiceCollection services, IConfiguration configuration)
    {
        // Infrastructure (repositories, external services, migrations)
        services.AddStrategyEngineInfrastructure(configuration);

        // MediatR for CQRS — registers all handlers from the assembly
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));

        // Application use cases / handlers
        services.AddScoped<IMarketDataService, MarketDataService>();
        services.AddScoped<IQuotingService, QuotingService>();
        services.AddScoped<IExecutionService, ExecutionService>();

        return services;
    }
}