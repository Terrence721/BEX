using BEX.Pricing.Domain;

namespace BEX.Pricing.Application;

/// <summary>
/// Application service for pricing computations and quote operations.
/// </summary>
public interface IPricingService
{
    /// <summary>
    /// Computes a price quote for an instrument using the supplied parameters.
    /// </summary>
    Task<PricingQuote> ComputePriceAsync(PricingParameters parameters, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a pricing quote by its ID.
    /// </summary>
    Task<PricingQuote?> GetQuoteAsync(string quoteId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all pricing quotes for an instrument.
    /// </summary>
    Task<IEnumerable<PricingQuote>> GetQuotesByInstrumentAsync(string instrumentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the latest pricing quote for an instrument.
    /// </summary>
    Task<PricingQuote?> GetLatestQuoteAsync(string instrumentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all pricing quotes produced by a given model.
    /// </summary>
    Task<IEnumerable<PricingQuote>> GetQuotesByModelAsync(PricingModel model, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a pricing quote.
    /// </summary>
    Task<bool> RemoveQuoteAsync(string quoteId, CancellationToken cancellationToken = default);
}
