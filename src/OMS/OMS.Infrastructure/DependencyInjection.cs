using BEX.OMS.Domain;
using BEX.OMS.Infrastructure.Publishers;
using BEX.OMS.Infrastructure.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;


namespace BEX.OMS.Infrastructure;

/// <summary>
/// Extension methods for registering the OMS Infrastructure layer services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the Infrastructure layer (repositories).
    /// Connection string is read from the "BexSql" config section (overridable via
    /// BEX_SQL_CONNECTION / the Cloud SQL instance in production).
    /// </summary>
    public static IServiceCollection AddOmsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("BexSql")
            ?? throw new InvalidOperationException("Connection string 'BexSql' not found in configuration.");

        // Repository implementations — Cloud SQL replaces the in-memory repository.
        services.AddScoped(sp => new SqlOrderRepository(connectionString));
        services.AddScoped(sp => new SqlExecutionReportRepository(connectionString));
        services.AddScoped<IClientRepository, InMemoryClientRepository>();

        // Analytics event backbone (Phase 6.3): the OMS publishes trade events to the
        // analytics Pub/Sub topic. The in-memory double stands in until the GCP Pub/Sub
        // publisher (workload-identity service account, item #13) lands.
        services.AddScoped<ITradeEventPublisher, InMemoryTradeEventPublisher>();

        return services;
    }
}