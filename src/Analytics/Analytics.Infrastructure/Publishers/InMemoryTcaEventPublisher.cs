using BEX.Analytics.Domain;

namespace BEX.Analytics.Infrastructure.Publishers;

/// <summary>
/// In-memory ITcaEventPublisher (stands in for the Google Pub/Sub publisher until
/// the GCP SDK lands with the item #13 workload-identity pipeline). Captures the
/// published events so callers — and the integration tests — can assert on what the
/// Analytics service would have streamed into bex_analytics.
/// </summary>
public sealed class InMemoryTcaEventPublisher : ITcaEventPublisher
{
    private readonly List<TcaEvent> _events = new();

    public void Publish(TcaEvent tcaEvent) => _events.Add(tcaEvent);

    public IReadOnlyList<TcaEvent> Published => _events.ToList();
}
