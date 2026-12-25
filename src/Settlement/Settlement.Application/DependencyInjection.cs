namespace BEX.Settlement.Application;

using BEX.Settlement.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering the Settlement Application layer services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the Application layer (use cases, handlers, validators) and delegates
    /// to Infrastructure for data access / external services. Configuration is accepted
    /// so the Cloud SQL store swap (workload-identity pipeline, item #13) has a place
    /// to read its connection settings from.
    /// </summary>
    public static IServiceCollection AddSettlementApplication(this IServiceCollection services, IConfiguration configuration)
    {
        // Infrastructure (settlement instruction store + trade.settled publisher)
        services.AddSettlementInfrastructure();

        // Application use cases / handlers
        services.AddScoped<ISettlementService, SettlementService>();

        return services;
    }
}
