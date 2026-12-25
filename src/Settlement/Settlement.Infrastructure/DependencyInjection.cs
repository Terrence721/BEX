namespace BEX.Settlement.Infrastructure;

using BEX.Settlement.Domain;
using BEX.Settlement.Infrastructure.Publishers;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering the Settlement Infrastructure layer services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the Infrastructure layer (settlement instruction store + the
    /// <c>trade.settled</c> event publisher). Cloud SQL replaces the in-memory
    /// repository when the production persistence pipeline lands.
    /// </summary>
    public static IServiceCollection AddSettlementInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<ISettlementRepository, InMemorySettlementRepository>();

        // Settlement event backbone: the Settlement service publishes to the
        // trade.settled Pub/Sub topic. The in-memory double stands in until the
        // GCP Pub/Sub publisher (workload-identity service account, item #13) lands.
        services.AddScoped<ISettlementEventPublisher, InMemorySettlementEventPublisher>();
        return services;
    }
}
