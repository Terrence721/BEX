namespace BEX.Settlement.Domain;

/// <summary>
/// Port for the settlement hold gate. When a client is held (by an
/// unacknowledged Critical compliance alert, in the cross-context
/// obligation), the settlement service rejects confirm/settle/fail for
/// that client.
///
/// The port is deliberately abstract (plain strings, no compliance types)
/// so the Settlement service and its tests run hermetically — the
/// Compliance context publishes a wire record to a consumer that marks and
/// releases holds, and this gate is the settlement side of that bridge.
/// The in-memory double stands in for the production gate, the same
/// GCP-free posture as <c>ISettlementEventPublisher</c>.
/// </summary>
public interface ISettlementHoldGate
{
    /// <summary>
    /// Marks a client as held. Settlement transitions for that client are
    /// rejected until the hold is released.
    /// </summary>
    void MarkHeld(string clientId);

    /// <summary>
    /// Releases the hold on a client. No-op if the client is not held.
    /// </summary>
    void MarkReleased(string clientId);

    /// <summary>
    /// Whether a client is currently held.
    /// </summary>
    bool IsHeld(string clientId);
}
