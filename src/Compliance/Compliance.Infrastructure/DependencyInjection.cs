namespace BEX.Compliance.Infrastructure;

using BEX.Compliance.Domain;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering the Compliance Infrastructure layer services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the Infrastructure layer (surveillance alert store).
    /// Cloud SQL replaces the in-memory repository when the production persistence
    /// pipeline (workload-identity service account, item #13) lands.
    /// </summary>
    public static IServiceCollection AddComplianceInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<ISurveillanceRepository, InMemorySurveillanceRepository>();
        return services;
    }
}
