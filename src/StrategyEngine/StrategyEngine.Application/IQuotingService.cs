using BEX.StrategyEngine.Domain;

namespace BEX.StrategyEngine.Application;

/// <summary>
/// Application service for quote operations.
/// </summary>
public interface IQuotingService
{
    /// <summary>
    /// Gets a two-way quote for the given client, instrument class, and instrument.
    /// </summary>
    Task<Quote> GetQuoteAsync(string clientId, string instrumentClass, string instrumentId, decimal requestedSize, CancellationToken cancellationToken = default);
}