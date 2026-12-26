namespace BEX.Analytics.Application;

using BEX.Analytics.Infrastructure;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the Application layer (use cases, handlers, validators) and delegates
    /// to Infrastructure for data access / external services.
    /// </summary>
    public static IServiceCollection AddAnalyticsApplication(this IServiceCollection services, IConfiguration configuration)
    {
        // CQRS mediator — registers all handlers from the assembly
        // cspell:ignore Mediat
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));

        // Infrastructure (reference data store)
        services.AddAnalyticsInfrastructure();

        // Application use cases / handlers
        services.AddScoped<ITcaService, TcaService>();

        return services;
    }
}
