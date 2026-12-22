namespace BEX.Risk.Domain;

/// <summary>
/// The result of a single pre-trade or post-trade risk check against an order.
/// </summary>
public sealed record RiskCheck(
    string CheckId,
    string OrderId,
    string ClientId,
    string InstrumentId,
    RiskCheckType CheckType,
    RiskStatus Status,
    string? BreachReason,
    DateTimeOffset CheckedAtUtc)
{
    /// <summary>
    /// Stamped with the current UTC time when the caller does not supply one, so a check
    /// is always attributable to the moment it ran.
    /// </summary>
    public DateTimeOffset CheckedAt { get; init; } = CheckedAtUtc == default ? DateTimeOffset.UtcNow : CheckedAtUtc;
}

/// <summary>
/// The type of risk check performed.
/// </summary>
public enum RiskCheckType
{
    CreditLimit,
    MaxOrderSize,
    PositionLimit,
    KillSwitch
}

/// <summary>
/// The outcome of a risk check.
/// </summary>
public enum RiskStatus
{
    Pass,
    Warning,
    Fail
}
