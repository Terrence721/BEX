using BEX.StrategyEngine.Domain;
using BEX.StrategyEngine.Infrastructure.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BEX.StrategyEngine.Infrastructure;

/// <summary>
/// Extension methods for registering the StrategyEngine Infrastructure layer services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the Infrastructure layer (SchemaMigrator, Cloud SQL repositories).
    /// Connection string is read from the "BexSql" config section (overridable via
    /// BEX_SQL_CONNECTION / the Cloud SQL instance in production).
    /// </summary>
    public static IServiceCollection AddStrategyEngineInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("BexSql")
            ?? throw new InvalidOperationException("Connection string 'BexSql' not found in configuration.");

        // SchemaMigrator — resolves its migrations/seeds directories relative to the app base.
        services.AddSingleton(_ => new SchemaMigrator(
            connectionString,
            Path.Combine(AppContext.BaseDirectory, "..", "..", "db", "migrations"),
            Path.Combine(AppContext.BaseDirectory, "..", "..", "db", "seeds")));

        // Repository implementations — Cloud SQL replaces the in-memory repository.
        services.AddScoped<IStrategyAssignmentRepository>(sp => new SqlStrategyAssignmentRepository(connectionString));

        return services;
    }
}