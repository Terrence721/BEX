using BEX.Risk.Domain;
using BEX.Risk.Infrastructure.Correlation;
using BEX.Risk.Infrastructure.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BEX.Risk.Infrastructure;

/// <summary>
/// Extension methods for registering the Risk Infrastructure layer services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the Infrastructure layer (repositories).
    /// Connection string is read from the "BexSql" config section (overridable via
    /// BEX_SQL_CONNECTION / the Cloud SQL instance in production).
    /// </summary>
    public static IServiceCollection AddRiskInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("BexSql")
            ?? throw new InvalidOperationException("Connection string 'BexSql' not found in configuration.");

        // Repository implementations — Cloud SQL replaces the in-memory repository.
        services.AddScoped<IRiskCheckRepository>(sp => new SqlRiskCheckRepository(connectionString));
        services.AddScoped<IRiskLimitRepository>(sp => new SqlRiskLimitRepository(connectionString));
        services.AddScoped<IRiskBreachRepository>(sp => new SqlRiskBreachRepository(connectionString));

        // Post-execution correlation (the consuming half of the documented
        // order.filled → risk.breach contract). The in-memory consumer stands in
        // until the Pub/Sub subscriber lands (item #13): the same port, no Risk
        // service change. It is transient-on-a-shared-instance friendly — its
        // running-exposure ledger is process state, which is why the integration
        // tests pin one instance as a singleton; a real deployment reads position
        // exposure from the store instead of a local ledger.
        services.AddScoped<IRiskExecutionCorrelationConsumer>(sp => new InMemoryRiskExecutionCorrelationConsumer(
            sp.GetRequiredService<IRiskLimitRepository>(),
            sp.GetRequiredService<IRiskBreachRepository>()));

        return services;
    }
}
