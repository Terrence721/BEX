using BEX.Pricing.Domain;

namespace BEX.Pricing.Application.Tests;

/// <summary>
/// Unit tests for <see cref="PricingService"/>: price computation with parameter
/// validation and quote retrieval/removal, delegating to the pricing quote
/// repository.
/// </summary>
public sealed class PricingServiceTests
{
    private static PricingParameters ValidParameters(PricingModel model = PricingModel.Market, decimal spot = 100m)
    {
        return new PricingParameters("INST-1", spot, 100m, 0.05m, 0.01m, 0.5m, model);
    }

    [Fact]
    public async Task ComputePrice_ValidParameters_ReturnsQuoteWithBidAskMid()
    {
        // Arrange
        var repo = new TestQuoteRepository();
        var service = new PricingService(repo);

        // Act
        var quote = await service.ComputePriceAsync(ValidParameters(spot: 100m), TestContext.Current.CancellationToken);

        // Assert — mid is the spot, bid/ask spread around it.
        Assert.Equal(100m, quote.MidPrice);
        Assert.Equal(99.9m, quote.BidPrice);
        Assert.Equal(100.1m, quote.AskPrice);
        Assert.Equal("INST-1", quote.InstrumentId);
        Assert.Equal(PricingModel.Market, quote.Model);
        Assert.Single(repo.All);
        Assert.Same(quote, repo.All.Single());
    }

    [Fact]
    public async Task ComputePrice_NonPositiveSpot_Throws()
    {
        // Arrange
        var service = new PricingService(new TestQuoteRepository());

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ComputePriceAsync(ValidParameters(spot: 0m), TestContext.Current.CancellationToken));
        Assert.Contains("Spot price must be greater than zero.", ex.Message);
    }

    [Fact]
    public async Task ComputePrice_NonPositiveStrike_Throws()
    {
        // Arrange
        var service = new PricingService(new TestQuoteRepository());

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ComputePriceAsync(new PricingParameters("INST-1", 100m, 0m, 0.05m, 0.01m, 0.5m, PricingModel.Market), TestContext.Current.CancellationToken));
        Assert.Contains("Strike price must be greater than zero.", ex.Message);
    }

    [Fact]
    public async Task ComputePrice_NegativeVolatility_Throws()
    {
        // Arrange
        var service = new PricingService(new TestQuoteRepository());

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ComputePriceAsync(new PricingParameters("INST-1", 100m, 100m, -1m, 0.01m, 0.5m, PricingModel.Market), TestContext.Current.CancellationToken));
        Assert.Contains("Volatility must be non-negative.", ex.Message);
    }

    [Fact]
    public async Task ComputePrice_NegativeExpiry_Throws()
    {
        // Arrange
        var service = new PricingService(new TestQuoteRepository());

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ComputePriceAsync(new PricingParameters("INST-1", 100m, 100m, 0.05m, 0.01m, -0.5m, PricingModel.Market), TestContext.Current.CancellationToken));
        Assert.Contains("Time to expiry must be non-negative.", ex.Message);
    }

    [Fact]
    public async Task GetQuote_KnownId_ReturnsQuote()
    {
        // Arrange
        var repo = new TestQuoteRepository();
        var quote = await new PricingService(repo).ComputePriceAsync(ValidParameters(PricingModel.Market), TestContext.Current.CancellationToken);
        var service = new PricingService(repo);

        // Act
        var result = await service.GetQuoteAsync(quote.QuoteId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Same(quote, result);
    }

    [Fact]
    public async Task GetQuote_UnknownId_ReturnsNull()
    {
        // Arrange
        var service = new PricingService(new TestQuoteRepository());

        // Act
        var result = await service.GetQuoteAsync("missing", TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task GetQuotesByInstrument_ReturnsOnlyMatchingInstrument()
    {
        // Arrange
        var repo = new TestQuoteRepository();
        await new PricingService(repo).ComputePriceAsync(ValidParameters(), TestContext.Current.CancellationToken);
        await new PricingService(repo).ComputePriceAsync(new PricingParameters("INST-2", 50m, 50m, 0.05m, 0.01m, 0.5m, PricingModel.Market), TestContext.Current.CancellationToken);
        var service = new PricingService(repo);

        // Act
        var quotes = (await service.GetQuotesByInstrumentAsync("INST-1", TestContext.Current.CancellationToken)).ToList();

        // Assert
        Assert.Single(quotes);
        Assert.Equal("INST-1", quotes[0].InstrumentId);
    }

    [Fact]
    public async Task GetLatestQuote_ReturnsMostRecentForInstrument()
    {
        // Arrange
        var repo = new TestQuoteRepository();
        var first = await new PricingService(repo).ComputePriceAsync(ValidParameters(spot: 100m), TestContext.Current.CancellationToken);
        var second = await new PricingService(repo).ComputePriceAsync(ValidParameters(spot: 200m), TestContext.Current.CancellationToken);
        var service = new PricingService(repo);

        // Act
        var latest = await service.GetLatestQuoteAsync("INST-1", TestContext.Current.CancellationToken);

        // Assert
        Assert.Same(second, latest);
        Assert.NotSame(first, latest);
    }

    [Fact]
    public async Task GetQuotesByModel_ReturnsOnlyMatchingModel()
    {
        // Arrange
        var repo = new TestQuoteRepository();
        await new PricingService(repo).ComputePriceAsync(ValidParameters(PricingModel.Binomial), TestContext.Current.CancellationToken);
        await new PricingService(repo).ComputePriceAsync(ValidParameters(PricingModel.MonteCarlo), TestContext.Current.CancellationToken);
        var service = new PricingService(repo);

        // Act
        var quotes = (await service.GetQuotesByModelAsync(PricingModel.Binomial, TestContext.Current.CancellationToken)).ToList();

        // Assert
        Assert.Single(quotes);
        Assert.Equal(PricingModel.Binomial, quotes[0].Model);
    }

    [Fact]
    public async Task RemoveQuote_Existing_ReturnsTrue()
    {
        // Arrange
        var repo = new TestQuoteRepository();
        var quote = await new PricingService(repo).ComputePriceAsync(ValidParameters(), TestContext.Current.CancellationToken);
        var service = new PricingService(repo);

        // Act
        var removed = await service.RemoveQuoteAsync(quote.QuoteId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(removed);
        Assert.Empty(repo.All);
    }

    [Fact]
    public async Task RemoveQuote_Unknown_ReturnsFalse()
    {
        // Arrange
        var service = new PricingService(new TestQuoteRepository());

        // Act
        var removed = await service.RemoveQuoteAsync("missing", TestContext.Current.CancellationToken);

        // Assert
        Assert.False(removed);
    }

    private sealed class TestQuoteRepository : IPricingQuoteRepository
    {
        private readonly List<PricingQuote> _quotes = [];

        public PricingQuote? GetById(string quoteId) =>
            _quotes.FirstOrDefault(q => string.Equals(q.QuoteId, quoteId, StringComparison.OrdinalIgnoreCase));

        public IEnumerable<PricingQuote> GetByInstrumentId(string instrumentId) =>
            _quotes.Where(q => string.Equals(q.InstrumentId, instrumentId, StringComparison.OrdinalIgnoreCase));

        public PricingQuote? GetLatestByInstrumentId(string instrumentId) =>
            GetByInstrumentId(instrumentId).LastOrDefault();

        public IEnumerable<PricingQuote> GetByModel(PricingModel model) =>
            _quotes.Where(q => q.Model == model);

        public void Add(PricingQuote quote) => _quotes.Add(quote);

        public bool Remove(string quoteId) => _quotes.RemoveAll(q => string.Equals(q.QuoteId, quoteId, StringComparison.OrdinalIgnoreCase)) > 0;

        public IReadOnlyCollection<PricingQuote> All => _quotes;
    }
}
