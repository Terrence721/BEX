using BEX.Pricing.Domain;
using BEX.Pricing.Infrastructure.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BEX.Pricing.Infrastructure;

/// <summary>
/// Extension methods for registering the Pricing Infrastructure layer services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the Infrastructure layer (repositories).
    /// Connection string is read from the "BexSql" config section (overridable via
    /// BEX_SQL_CONNECTION / the Cloud SQL instance in production).
    /// </summary>
    public static IServiceCollection AddPricingInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("BexSql")
            ?? throw new InvalidOperationException("Connection string 'BexSql' not found in configuration.");

        // Repository implementations — Cloud SQL replaces the in-memory repository.
        services.AddScoped<IPricingQuoteRepository>(sp => new SqlPricingQuoteRepository(connectionString));

        return services;
    }
}
