using BEX.Pricing.Domain;

namespace BEX.Pricing.Application;

/// <summary>
/// Implementation of pricing computations and quote operations.
/// </summary>
public sealed class PricingService : IPricingService
{
    private readonly IPricingQuoteRepository _pricingQuoteRepository;

    public PricingService(IPricingQuoteRepository pricingQuoteRepository)
    {
        _pricingQuoteRepository = pricingQuoteRepository;
    }

    public Task<PricingQuote> ComputePriceAsync(PricingParameters parameters, CancellationToken cancellationToken = default)
    {
        parameters.Validate();

        // MVP: market-based quote. In production this would dispatch to the
        // cspell:ignore Scholes
        // appropriate pricing engine (BlackScholes / Binomial / MonteCarlo).
        var midPrice = parameters.SpotPrice;
        var bidPrice = midPrice * 0.999m;
        var askPrice = midPrice * 1.001m;

        var quote = new PricingQuote(
            Guid.NewGuid().ToString("N"),
            parameters.InstrumentId,
            bidPrice,
            askPrice,
            midPrice,
            parameters.Model,
            DateTimeOffset.UtcNow);

        _pricingQuoteRepository.Add(quote);

        return Task.FromResult(quote);
    }

    public Task<PricingQuote?> GetQuoteAsync(string quoteId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_pricingQuoteRepository.GetById(quoteId));
    }

    public Task<IEnumerable<PricingQuote>> GetQuotesByInstrumentAsync(string instrumentId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_pricingQuoteRepository.GetByInstrumentId(instrumentId));
    }

    public Task<PricingQuote?> GetLatestQuoteAsync(string instrumentId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_pricingQuoteRepository.GetLatestByInstrumentId(instrumentId));
    }

    public Task<IEnumerable<PricingQuote>> GetQuotesByModelAsync(PricingModel model, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_pricingQuoteRepository.GetByModel(model));
    }

    public Task<bool> RemoveQuoteAsync(string quoteId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_pricingQuoteRepository.Remove(quoteId));
    }
}
