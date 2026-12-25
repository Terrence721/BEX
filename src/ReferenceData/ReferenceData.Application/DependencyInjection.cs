namespace BEX.ReferenceData.Application;

using BEX.ReferenceData.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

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

        // Application use cases / handlers
        services.AddScoped<IReferenceDataService, ReferenceDataService>();

        return services;
    }
}
