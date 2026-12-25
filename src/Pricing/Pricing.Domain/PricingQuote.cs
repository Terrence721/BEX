namespace BEX.Pricing.Domain;

/// <summary>
/// A computed price quote for an instrument, including bid/ask prices and the
/// model that produced them.
/// </summary>
public sealed record PricingQuote(
    string QuoteId,
    string InstrumentId,
    decimal BidPrice,
    decimal AskPrice,
    decimal MidPrice,
    PricingModel Model,
    DateTimeOffset QuotedAtUtc)
{
    /// <summary>
    /// Stamped with the current UTC time when the caller does not supply one.
    /// </summary>
    public DateTimeOffset QuotedAt { get; init; } = QuotedAtUtc == default ? DateTimeOffset.UtcNow : QuotedAtUtc;
}

/// <summary>
/// The pricing model used to compute a quote.
/// </summary>
// cspell:ignore Scholes
public enum PricingModel
{
    BlackScholes,
    Binomial,
    MonteCarlo,
    Market
}
