namespace BEX.Analytics.Infrastructure;

using BEX.Analytics.Domain;
using BEX.Analytics.Infrastructure.Publishers;
using Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static IServiceCollection AddAnalyticsInfrastructure(this IServiceCollection services)
    {
        // TCA record store — a shared, in-memory stand-in until the analytics persistence
        // pipeline lands. Registered as a singleton (not scoped) so records written in one
        // request are still visible to the next: a scoped in-memory store would hand every
        // request scope a fresh, empty list, making the dashboard TCA screen a perpetual
        // "no trades". Seeded with client-1's filled ord-2003 legs (GBP/USD @ 1.2841) plus a
        // clean EUR/USD fill so the client list and the summary have rows in both directions.
        // cspell:ignore GBPUSD
        var tcaRepository = new InMemoryTcaRepository();
        tcaRepository.Add(new TcaRecord(
            "exec-2003-02", "ord-2003", "client-1", "GBPUSD",
            1.28350m, 1.28410m, 250m, 5.00m,
            new DateTimeOffset(2026, 1, 2, 9, 5, 2, TimeSpan.Zero)));
        tcaRepository.Add(new TcaRecord(
            "exec-2003-03", "ord-2003", "client-1", "GBPUSD",
            1.28420m, 1.28400m, 125m, 2.50m,
            new DateTimeOffset(2026, 1, 2, 9, 6, 0, TimeSpan.Zero)));
        services.AddSingleton<ITcaRepository>(tcaRepository);

        // Analytics event backbone (Phase 6.4): the Analytics service publishes TCA
        // events to the bex-tca-events Pub/Sub topic, which streams into bex_analytics
        // for the Looker Studio dashboards. The in-memory double stands in until the
        // GCP Pub/Sub publisher (workload-identity service account, item #13) lands.
        services.AddScoped<ITcaEventPublisher, InMemoryTcaEventPublisher>();
        return services;
    }
}
