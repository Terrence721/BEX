namespace BEX.Pricing.Domain;

/// <summary>
/// Input parameters for a pricing computation.
/// </summary>
public sealed record PricingParameters(
    string InstrumentId,
    decimal SpotPrice,
    decimal StrikePrice,
    decimal Volatility,
    decimal RiskFreeRate,
    decimal TimeToExpiry,
    PricingModel Model)
{
    /// <summary>
    /// Validates the parameters and throws if any are invalid.
    /// </summary>
    public void Validate()
    {
        if (SpotPrice <= 0) throw new InvalidOperationException("Spot price must be greater than zero.");
        if (StrikePrice <= 0) throw new InvalidOperationException("Strike price must be greater than zero.");
        if (Volatility < 0) throw new InvalidOperationException("Volatility must be non-negative.");
        if (TimeToExpiry < 0) throw new InvalidOperationException("Time to expiry must be non-negative.");
    }
}
