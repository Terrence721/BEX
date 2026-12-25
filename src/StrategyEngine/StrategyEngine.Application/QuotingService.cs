using BEX.StrategyEngine.Domain;

namespace BEX.StrategyEngine.Application;

/// <summary>
/// Implementation of quote retrieval using the capability-split quoting strategy factory.
/// </summary>
public sealed class QuotingService : IQuotingService
{
    private readonly IQuotingStrategyFactory _quotingStrategyFactory;

    public QuotingService(IQuotingStrategyFactory quotingStrategyFactory)
    {
        _quotingStrategyFactory = quotingStrategyFactory;
    }

    public Task<Quote> GetQuoteAsync(string clientId, string instrumentClass, string instrumentId, decimal requestedSize, CancellationToken cancellationToken = default)
    {
        var strategy = _quotingStrategyFactory.ResolveQuotingStrategy(clientId, instrumentClass);
        var context = new RequestContext(clientId, instrumentId, requestedSize);
        var quote = strategy.GetQuote(context);
        return Task.FromResult(quote);
    }
}