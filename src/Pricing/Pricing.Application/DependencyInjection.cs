using BEX.Pricing.Application;
using BEX.Pricing.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BEX.Pricing.Application;

/// <summary>
/// Extension methods for registering the Pricing Application layer services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the Application layer (use cases, handlers, validators) and delegates
    /// to Infrastructure for data access / external services.
    /// </summary>
    public static IServiceCollection AddPricingApplication(this IServiceCollection services, IConfiguration configuration)
    {
        // Infrastructure (repositories, external services)
        services.AddPricingInfrastructure(configuration);

        // Application use cases / handlers
        services.AddScoped<IPricingService, PricingService>();

        return services;
    }
}
