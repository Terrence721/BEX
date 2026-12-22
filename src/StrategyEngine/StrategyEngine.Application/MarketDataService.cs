using BEX.StrategyEngine.Domain;

namespace BEX.StrategyEngine.Application;

/// <summary>
/// Implementation of market data processing.
/// </summary>
public sealed class MarketDataService : IMarketDataService
{
    private readonly IMarketDataReactive _marketData;

    public MarketDataService(IMarketDataReactive marketData)
    {
        _marketData = marketData;
    }

    public Task ProcessTickAsync(Tick tick, CancellationToken cancellationToken = default)
    {
        _marketData.OnMarketDataUpdate(tick);
        return Task.CompletedTask;
    }
}