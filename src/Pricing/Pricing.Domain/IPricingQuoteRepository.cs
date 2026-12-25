namespace BEX.Pricing.Domain;

/// <summary>
/// Repository for pricing quote persistence and retrieval.
/// </summary>
public interface IPricingQuoteRepository
{
    /// <summary>
    /// Gets a pricing quote by its ID.
    /// </summary>
    PricingQuote? GetById(string quoteId);

    /// <summary>
    /// Gets all pricing quotes for an instrument.
    /// </summary>
    IEnumerable<PricingQuote> GetByInstrumentId(string instrumentId);

    /// <summary>
    /// Gets the latest pricing quote for an instrument.
    /// </summary>
    PricingQuote? GetLatestByInstrumentId(string instrumentId);

    /// <summary>
    /// Gets all pricing quotes produced by a given model.
    /// </summary>
    IEnumerable<PricingQuote> GetByModel(PricingModel model);

    /// <summary>
    /// Adds a new pricing quote.
    /// </summary>
    void Add(PricingQuote quote);

    /// <summary>
    /// Removes a pricing quote.
    /// </summary>
    bool Remove(string quoteId);
}
