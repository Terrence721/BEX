namespace BEX.Compliance.Infrastructure;

using BEX.Compliance.Domain;
using BEX.Compliance.Infrastructure.Publishers;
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
        // Surveillance alert store — a shared, in-memory stand-in until Cloud SQL replaces it
        // (workload-identity service account, item #13). Registered as a singleton (not scoped)
        // so an alert recorded in one request is still visible to the next: a scoped in-memory
        // dictionary would hand every request scope a fresh, empty store, making the dashboard
        // alerts screens a perpetual "no alerts". Seeded with two unacknowledged alerts for
        // client-1 — the default client id the workbench hardcodes across screens.
        var surveillanceRepository = new InMemorySurveillanceRepository();
        surveillanceRepository.Add(new SurveillanceAlert(
            "alert-2003-watch", "ord-2003", "client-1", "GBPUSD",
            // cspell:ignore GBPUSD watchlist
            "rule-watchlist-01", "WatchlistMatch", SurveillanceSeverity.Critical,
            "Counterparty matched to the insider-dealing watch list", 0m, 1m,
            new DateTimeOffset(2026, 1, 2, 9, 10, 0, TimeSpan.Zero)));
        surveillanceRepository.Add(new SurveillanceAlert(
            "alert-2001-volume", "ord-2001", "client-1", "EURUSD",
            // cspell:ignore EURUSD
            "rule-volume-01", "VolumeSpike", SurveillanceSeverity.Warning,
            "Order volume 2x the 30-day rolling average", 500000m, 1000000m,
            new DateTimeOffset(2026, 1, 2, 8, 20, 0, TimeSpan.Zero)));
        services.AddSingleton<ISurveillanceRepository>(surveillanceRepository);
        services.AddScoped<ISurveillanceAlertPublisher, InMemoryComplianceAlertPublisher>();
        return services;
    }
}
