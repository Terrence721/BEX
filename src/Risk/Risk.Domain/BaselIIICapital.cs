namespace BEX.Risk.Domain;

/// <summary>
/// Basel III capital charge calculation for a client's positions.
/// Implements the standardized approach for credit risk: risk-weighted assets
/// (RWA) multiplied by the minimum capital ratio (8%).
/// </summary>
public sealed record BaselIIICapital(
    string ClientId,
    decimal ExposureAtDefault,
    decimal RiskWeight,
    DateTimeOffset CalculatedAtUtc)
{
    /// <summary>
    /// Minimum capital ratio under Basel III standardized approach (8%).
    /// </summary>
    public const decimal MinimumCapitalRatio = 0.08m;

    /// <summary>
    /// Risk-weighted assets = exposure at default × risk weight.
    /// </summary>
    public decimal RiskWeightedAssets => ExposureAtDefault * RiskWeight;

    /// <summary>
    /// Required capital = RWA × minimum capital ratio.
    /// </summary>
    public decimal RequiredCapital => RiskWeightedAssets * MinimumCapitalRatio;

    /// <summary>
    /// Stamped with the current UTC time when the caller does not supply one.
    /// </summary>
    public DateTimeOffset CalculatedAt { get; init; } = CalculatedAtUtc == default ? DateTimeOffset.UtcNow : CalculatedAtUtc;
}

/// <summary>
/// Risk weight bands under the Basel III standardized approach.
/// </summary>
public static class BaselIIIRiskWeights
{
    /// <summary>Sovereign / central bank — 0%</summary>
    public const decimal Sovereign = 0m;

    /// <summary>Public sector entity — 20%</summary>
    public const decimal PublicSector = 0.20m;

    /// <summary>Bank — 50%</summary>
    public const decimal Bank = 0.50m;

    /// <summary>Corporate — 100%</summary>
    public const decimal Corporate = 1m;

    /// <summary>Retail — 75%</summary>
    public const decimal Retail = 0.75m;
}
