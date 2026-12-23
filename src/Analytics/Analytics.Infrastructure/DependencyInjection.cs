namespace BEX.Analytics.Infrastructure;

using BEX.Analytics.Domain;
using BEX.Analytics.Infrastructure.Publishers;
using Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static IServiceCollection AddAnalyticsInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<ITcaRepository, InMemoryTcaRepository>();

        // Analytics event backbone (Phase 6.4): the Analytics service publishes TCA
        // events to the bex-tca-events Pub/Sub topic, which streams into bex_analytics
        // for the Looker Studio dashboards. The in-memory double stands in until the
        // GCP Pub/Sub publisher (workload-identity service account, item #13) lands.
        services.AddScoped<ITcaEventPublisher, InMemoryTcaEventPublisher>();
        return services;
    }
}
