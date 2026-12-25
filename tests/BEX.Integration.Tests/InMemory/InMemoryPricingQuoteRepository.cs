using BEX.Pricing.Domain;

namespace BEX.Integration.Tests.InMemory;

/// <summary>
/// In-memory implementation of IPricingQuoteRepository (stands in for the Cloud SQL store).
/// </summary>
public sealed class InMemoryPricingQuoteRepository : IPricingQuoteRepository
{
    private readonly Dictionary<string, PricingQuote> _quotes = new(StringComparer.OrdinalIgnoreCase);

    public PricingQuote? GetById(string quoteId) =>
        _quotes.TryGetValue(quoteId, out var quote) ? quote : null;

    public IEnumerable<PricingQuote> GetByInstrumentId(string instrumentId) =>
        _quotes.Values.Where(q => string.Equals(q.InstrumentId, instrumentId, StringComparison.OrdinalIgnoreCase));

    public PricingQuote? GetLatestByInstrumentId(string instrumentId) =>
        _quotes.Values
            .Where(q => string.Equals(q.InstrumentId, instrumentId, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(q => q.QuotedAtUtc)
            .FirstOrDefault();

    public IEnumerable<PricingQuote> GetByModel(PricingModel model) =>
        _quotes.Values.Where(q => q.Model == model);

    public void Add(PricingQuote quote)
    {
        if (_quotes.ContainsKey(quote.QuoteId))
            throw new InvalidOperationException($"Pricing quote '{quote.QuoteId}' already exists.");
        _quotes[quote.QuoteId] = quote;
    }

    public bool Remove(string quoteId) =>
        _quotes.Remove(quoteId);
}