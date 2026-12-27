using System.Net.Http;
using BEX.Pricing.Domain;
using BEX.Pricing.Infrastructure.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BEX.Pricing.Infrastructure;

/// <summary>
/// Extension methods for registering the Pricing Infrastructure layer services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Configuration section for the external FX reference-rate source
    /// (Frankfurter / ECB). Optional: the provider falls back to the public
    /// Frankfurter endpoint when no base address is configured.
    /// </summary>
    public const string FxRatesSectionName = "FxRates";

    /// <summary>
    /// Registers the Infrastructure layer (repositories, external services).
    /// Connection string is read from the "BexSql" config section (overridable via
    /// BEX_SQL_CONNECTION / the Cloud SQL instance in production).
    /// </summary>
    public static IServiceCollection AddPricingInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("BexSql")
            ?? throw new InvalidOperationException("Connection string 'BexSql' not found in configuration.");

        // Repository implementations — Cloud SQL replaces the in-memory repository.
        services.AddScoped<IPricingQuoteRepository>(sp => new SqlPricingQuoteRepository(connectionString));

        // Reference FX rates: no-key Frankfurter / ECB source with an in-memory
        // cache so a polling ticker does not hammer the upstream on every call.
        // The provider is a singleton (the cache must outlive requests); the
        // HttpClient itself comes from the factory, so socket handling stays
        // healthy over the process lifetime.
        var fxBaseAddress = configuration.GetSection(FxRatesSectionName)["BaseAddress"];
        services.AddHttpClient("frankfurter", client =>
        {
            if (!string.IsNullOrWhiteSpace(fxBaseAddress))
            {
                client.BaseAddress = new Uri(fxBaseAddress);
            }
        });
        services.AddSingleton<IFxRateProvider>(sp => new FrankfurterFxRateProvider(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient("frankfurter"),
            sp.GetRequiredService<ILogger<FrankfurterFxRateProvider>>()));

        return services;
    }
}
