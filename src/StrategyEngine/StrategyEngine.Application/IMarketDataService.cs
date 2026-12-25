using BEX.StrategyEngine.Domain;

namespace BEX.StrategyEngine.Application;

/// <summary>
/// Application service for market data operations.
/// </summary>
public interface IMarketDataService
{
    /// <summary>
    /// Processes an incoming market data tick and distributes it to the price provider.
    /// </summary>
    Task ProcessTickAsync(Tick tick, CancellationToken cancellationToken = default);
}