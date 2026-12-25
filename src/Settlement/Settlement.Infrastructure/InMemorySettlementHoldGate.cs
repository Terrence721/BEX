namespace BEX.Settlement.Infrastructure;

using BEX.Settlement.Domain;

/// <summary>
/// In-memory ISettlementHoldGate. Tracks, per client, how many unacknowledged
/// Critical compliance alerts are holding that client's settlements. Stands in
/// for the production hold gate the same GCP-free way the other in-memory
/// doubles do. A client is held while its count is &gt; 0; acknowledging the
/// last unacknowledged Critical alert brings it back to 0 and releases the
/// client.
/// </summary>
public sealed class InMemorySettlementHoldGate : ISettlementHoldGate
{
    private readonly Dictionary<string, int> _heldClientCounts = new(StringComparer.OrdinalIgnoreCase);

    public void MarkHeld(string clientId) =>
        _heldClientCounts[clientId] = _heldClientCounts.GetValueOrDefault(clientId) + 1;

    public void MarkReleased(string clientId)
    {
        if (_heldClientCounts.TryGetValue(clientId, out var count) && count > 0)
            _heldClientCounts[clientId] = count - 1;
    }

    public bool IsHeld(string clientId) =>
        _heldClientCounts.TryGetValue(clientId, out var count) && count > 0;
}
