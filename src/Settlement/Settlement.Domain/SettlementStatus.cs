namespace BEX.Settlement.Domain;

/// <summary>
/// Lifecycle status of a post-trade settlement instruction.
/// </summary>
public enum SettlementStatus
{
    Pending,
    Confirmed,
    Settled,
    Failed
}
