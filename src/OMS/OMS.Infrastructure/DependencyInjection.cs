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
        services.AddScoped<IOrderRepository>(sp => new SqlOrderRepository(connectionString));
        services.AddScoped<IExecutionReportRepository>(sp => new SqlExecutionReportRepository(connectionString));
        // Client store — a shared, in-memory stand-in until clients are persisted in Cloud SQL.
        // Registered as a singleton (not scoped) so a client onboarded in one request is still
        // visible to the next: a scoped in-memory dictionary would hand every request scope a
        // fresh, empty store, making GET/PUT for any client a perpetual 404. Seeded with
        // "client-1" — the default client id the workbench hardcodes across screens.
        var clientRepository = new InMemoryClientRepository();
        clientRepository.Add(new Client("client-1", "Client 1", ClientType.Institutional));
        services.AddSingleton<IClientRepository>(clientRepository);

        // Analytics event backbone (Phase 6.3): the OMS publishes trade events to the
        // analytics Pub/Sub topic. The in-memory double stands in until the GCP Pub/Sub
        // publisher (workload-identity service account, item #13) lands.
        services.AddScoped<ITradeEventPublisher, InMemoryTradeEventPublisher>();

        return services;
    }
}