namespace BEX.OMS.Domain;

/// <summary>
/// Publishes OMS trade events to the analytics Pub/Sub topic (Phase 6.3).
/// The OMS keeps this GCP-free: production will swap the in-memory double for
/// a Google Pub/Sub publisher (the GKE pod's workload-identity service account
/// holds the topic's publisher grant), and the managed BigQuery destination
/// streams fills into bex_analytics.
/// </summary>
public interface ITradeEventPublisher
{
    /// <summary>
    /// Publishes a trade event to the analytics backbone.
    /// </summary>
    void Publish(TradeEvent tradeEvent);
}
