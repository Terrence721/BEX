using BEX.Settlement.Domain;

namespace BEX.Settlement.Infrastructure.Publishers;

/// <summary>
/// In-memory ISettlementEventPublisher (stands in for the Google Pub/Sub publisher
/// until the GCP SDK lands with the item #13 workload-identity pipeline). Captures
/// the published events so callers — and the integration tests — can assert on what
/// the Settlement service would have streamed to the <c>trade.settled</c> topic.
/// </summary>
public sealed class InMemorySettlementEventPublisher : ISettlementEventPublisher
{
    private readonly List<SettlementEvent> _events = new();

    public void Publish(SettlementEvent settlementEvent) => _events.Add(settlementEvent);

    public IReadOnlyList<SettlementEvent> Published => _events.ToList();
}
