namespace BEX.StrategyEngine.Domain;

/// <summary>
/// Binds a (client, instrument class) to a strategy. A canary version can be attached
/// with a traffic weight (0-100); when active, a deterministic slice of traffic resolves
/// to the canary strategy while the rest stays on the stable strategy.
/// </summary>
public sealed record StrategyAssignment(
    string ClientId,
    string InstrumentClass,
    string StrategyId,
    string Version,
    DateTimeOffset EffectiveFrom,
    string? CanaryStrategyId = null,
    string? CanaryVersion = null,
    int CanaryWeight = 0)
{
    public bool HasCanary => !string.IsNullOrEmpty(CanaryStrategyId) && CanaryWeight > 0;
}