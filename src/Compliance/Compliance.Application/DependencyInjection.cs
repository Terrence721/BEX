namespace BEX.Compliance.Application;

using BEX.Compliance.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering the Compliance Application layer services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the Application layer (use cases, handlers, validators) and delegates
    /// to Infrastructure for data access / external services. Configuration is accepted
    /// so the Cloud SQL store swap (workload-identity pipeline, item #13) has a place
    /// to read its connection settings from.
    /// </summary>
    public static IServiceCollection AddComplianceApplication(this IServiceCollection services, IConfiguration configuration)
    {
        // Infrastructure (surveillance alert store)
        services.AddComplianceInfrastructure();

        // Application use cases / handlers
        services.AddScoped<ISurveillanceService, SurveillanceService>();

        return services;
    }
}
