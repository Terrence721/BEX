namespace BEX.ReferenceData.Infrastructure;

using BEX.ReferenceData.Domain;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering the Reference Data Infrastructure layer services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the Infrastructure layer (in-memory reference data store).
    /// A SQL store replaces the in-memory repository when the persistence pipeline lands.
    /// </summary>
    public static IServiceCollection AddReferenceDataInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<IReferenceDataRepository, InMemoryReferenceDataRepository>();
        return services;
    }
}
