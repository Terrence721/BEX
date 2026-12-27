using BEX.Pricing.Application;
using BEX.Pricing.Infrastructure;
using MediatR;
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

        // CQRS — registers all handlers from the assembly
        // cspell:ignore Mediat
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));

        // Application use cases / handlers
        services.AddScoped<IPricingService, PricingService>();
        services.AddScoped<IFxRateService, FxRateService>();

        return services;
    }
}
