using BEX.ReferenceData.Infrastructure;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BEX.ReferenceData.Application;

/// <summary>
/// Extension methods for registering the Reference Data Application layer services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the Application layer (use cases, handlers, validators) and delegates
    /// to Infrastructure for data access / external services.
    /// </summary>
    public static IServiceCollection AddReferenceDataApplication(this IServiceCollection services, IConfiguration configuration)
    {
        // Infrastructure (reference data store)
        services.AddReferenceDataInfrastructure();

        // CQRS mediator — registers all handlers from the assembly
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));

        // Application use cases / handlers
        services.AddScoped<IReferenceDataService, ReferenceDataService>();

        return services;
    }
}