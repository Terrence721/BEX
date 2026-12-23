using BEX.OMS.Domain;

namespace BEX.OMS.Infrastructure.Publishers;

/// <summary>
/// In-memory ITradeEventPublisher (stands in for the Google Pub/Sub publisher until
/// the GCP SDK lands with the item #13 workload-identity pipeline). Captures the
/// published events so callers — and the integration tests — can assert on what the
/// OMS would have streamed to BigQuery.
/// </summary>
public class InMemoryTradeEventPublisher : ITradeEventPublisher
{
    private readonly List<TradeEvent> _events = new();

    public void Publish(TradeEvent tradeEvent) => _events.Add(tradeEvent);

    public IReadOnlyList<TradeEvent> Published => _events.ToList();
}
