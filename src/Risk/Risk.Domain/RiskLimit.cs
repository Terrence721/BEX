namespace BEX.Risk.Domain;

/// <summary>
/// A configurable risk limit applied to a client (optionally scoped to an instrument).
/// </summary>
public sealed record RiskLimit(
    string LimitId,
    string ClientId,
    string? InstrumentId,
    RiskLimitType LimitType,
    decimal LimitValue,
    bool IsActive,
    DateTimeOffset CreatedAtUtc)
{
    /// <summary>
    /// Stamped with the current UTC time when the caller does not supply one.
    /// </summary>
    public DateTimeOffset CreatedAt { get; init; } = CreatedAtUtc == default ? DateTimeOffset.UtcNow : CreatedAtUtc;
}

/// <summary>
/// The type of risk limit.
/// </summary>
public enum RiskLimitType
{
    CreditLimit,
    MaxOrderSize,
    PositionLimit
}
