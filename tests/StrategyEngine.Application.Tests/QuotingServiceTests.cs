// cspell:ignore EURUSD GBPUSD

using BEX.StrategyEngine.Domain;

namespace BEX.StrategyEngine.Application.Tests;

/// <summary>
/// Unit tests for <see cref="QuotingService"/>: resolution of a quoting strategy
/// for the (client, instrument class) pair and construction of the request context
/// handed to it.
/// </summary>
public sealed class QuotingServiceTests
{
    [Fact]
    public async Task GetQuote_ResolvesStrategyAndBuildsContext()
    {
        // Arrange
        var strategy = new RecordingQuotingStrategy();
        var factory = new RecordingQuotingStrategyFactory(strategy);
        var service = new QuotingService(factory);

        // Act
        var quote = await service.GetQuoteAsync("client-1", "spot", "EURUSD", 50_000m, TestContext.Current.CancellationToken);

        // Assert — the strategy saw the exact client/instrument/size requested.
        Assert.Equal("client-1", strategy.Context!.ClientId);
        Assert.Equal("EURUSD", strategy.Context.InstrumentId);
        Assert.Equal(50_000m, strategy.Context.RequestedSize);
        Assert.Equal("client-1", factory.ResolvedClientId);
        Assert.Equal("spot", factory.ResolvedInstrumentClass);

        // The quote flows back from the strategy untouched.
        Assert.Equal("EURUSD", quote.InstrumentId);
        Assert.Same(strategy.LastQuote, quote);
    }

    [Fact]
    public async Task GetQuote_StrategyQuotePropagates()
    {
        // Arrange
        var strategy = new RecordingQuotingStrategy(
            new Quote("EURUSD", 1.08m, 1.09m, DateTimeOffset.UtcNow));
        var service = new QuotingService(new RecordingQuotingStrategyFactory(strategy));

        // Act
        var quote = await service.GetQuoteAsync("client-1", "spot", "EURUSD", 100_000m, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(1.08m, quote.Bid);
        Assert.Equal(1.09m, quote.Offer);
        Assert.Equal("EURUSD", quote.InstrumentId);
    }

    // ---- fakes ----

    private sealed class RecordingQuotingStrategyFactory : IQuotingStrategyFactory
    {
        private readonly IQuotingStrategy _strategy;

        public RecordingQuotingStrategyFactory(IQuotingStrategy strategy) => _strategy = strategy;

        public string? ResolvedClientId { get; private set; }
        public string? ResolvedInstrumentClass { get; private set; }
        public IQuotingStrategy ResolvedStrategy => _strategy;

        public IQuotingStrategy ResolveQuotingStrategy(string clientId, string instrumentClass)
        {
            ResolvedClientId = clientId;
            ResolvedInstrumentClass = instrumentClass;
            return _strategy;
        }
    }

    private sealed class RecordingQuotingStrategy : IQuotingStrategy
    {
        private readonly Quote _quote;

        public RecordingQuotingStrategy(Quote? quote = null)
        {
            _quote = quote ?? new Quote("EURUSD", 1.08m, 1.09m, DateTimeOffset.UtcNow);
        }

        public string StrategyId => "stub-quote";
        public string Version => "1";

        public RequestContext? Context { get; private set; }
        public Quote? LastQuote { get; private set; }

        public Quote GetQuote(RequestContext context)
        {
            Context = context;
            LastQuote = _quote with { InstrumentId = context.InstrumentId };
            return LastQuote;
        }
    }
}
