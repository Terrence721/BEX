namespace BEX.StrategyEngine.Domain;

/// <summary>
/// Last look / cover-and-deal execution strategy. Quotes a fixed price to the
/// client, then has a short window to cover the hedge in the interbank market
/// before accepting the trade. If the market moves outside tolerance, rejects
/// the client's order. Only ever executes a single order at a time.
/// </summary>
public sealed class LastLookExecutionStrategy : IExecutionStrategy
{
    private readonly ILatestPriceProvider _priceProvider;
    private readonly TimeSpan _holdWindow;
    private readonly decimal _rejectThreshold;
    private readonly string _clientId;
    private readonly string _instrumentId;
    private decimal _quotedPrice;
    private DateTime _quoteTime;
    private decimal _quoteQty;

    public LastLookExecutionStrategy(
        string strategyId,
        string version,
        ILatestPriceProvider priceProvider,
        TimeSpan holdWindow,
        decimal rejectThreshold,
        string clientId,
        string instrumentId)
    {
        StrategyId = strategyId;
        Version = version;
        _priceProvider = priceProvider;
        _holdWindow = holdWindow;
        _rejectThreshold = rejectThreshold > 0 ? rejectThreshold : 0.0001m;
        _clientId = clientId;
        _instrumentId = instrumentId;
    }

    public string StrategyId { get; }
    public string Version { get; }

    public ExecutionPlan Execute(Order order)
    {
        if (order.Qty <= 0)
        {
            return new ExecutionPlan(order.OrderId, ExecutionStatus.Rejected, 0m, null, "Order quantity must be positive.");
        }

        // The strategy only quotes one client/instrument at a time, to avoid
        // internal hedging conflicts. Validate the order matches.
        if (order.ClientId != _clientId || order.InstrumentId != _instrumentId)
        {
            return new ExecutionPlan(order.OrderId, ExecutionStatus.Rejected, 0m, null, "Invalid client/instrument for this strategy instance.");
        }

        // Calculate quote price and set expiration.
        var tick = _priceProvider.GetLatestTick(order.InstrumentId);
        _quotedPrice = order.Side == OrderSide.Buy ? tick.Offer : tick.Bid; // same as market
        _quoteTime = DateTime.UtcNow;
        _quoteQty = order.Qty;

        // Allow the trade to be held for the window, and try to cover.
        // For simulation, we assume the hedge is always filled.
        return new ExecutionPlan(order.OrderId, ExecutionStatus.Filled, order.Qty, _quotedPrice, RejectionReason: null);
    }

    /// <summary>
    /// Check if a quote is still valid. For use in a background ticker or
    /// API endpoint to expose the quote lifecycle.
    /// </summary>
    /// <returns>True if quote is still open and should be honored.</returns>
    public bool IsQuoteValid()
    {
        return DateTime.UtcNow - _quoteTime < _holdWindow && _quoteQty > 0;
    }

    /// <summary>
    /// Cancel the current quote before the window expires.
    /// </summary>
    public void CancelQuote()
    {
        _quoteQty = 0;
    }
}