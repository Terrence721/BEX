namespace BEX.Risk.Domain;

/// <summary>
/// Wire record for a post-execution fill that Risk correlates against the client's
/// active limits. Carries plain values only — no Analytics (or any other context's)
/// types — so Risk stays hermetic: the Analytics TCA pipeline and the Risk breach
/// pipeline meet on this contract, not on each other's domain.
/// </summary>
public sealed record ExecutionCorrelationEvent(
    string OrderId,
    string TradeId,
    string ClientId,
    string InstrumentId,
    decimal ExecutedQuantity,
    decimal ExecutedNotional,
    decimal SlippageBps,
    decimal ImplementationShortfall,
    decimal ImplementationShortfallBps,
    DateTimeOffset CorrelatedAtUtc);
