using BEX.StrategyEngine.Domain;

namespace BEX.StrategyEngine.Application;

/// <summary>
/// Implementation of market data processing.
/// Processes ticks via IMarketDataReactive so the in-memory price provider is updated.
/// </summary>
public sealed class MarketDataService : IMarketDataService
{
    private readonly IMarketDataReactive _marketData;

    public MarketDataService(IMarketDataReactive marketData)
    {
        _marketData = marketData;
    }

    public async Task ProcessTickAsync(Tick tick, CancellationToken cancellationToken = default)
    {
        // Update the in-memory provider
        _marketData.OnMarketDataUpdate(tick);
        await Task.CompletedTask;
    }
}