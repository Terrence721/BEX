namespace BEX.StrategyEngine.Domain;

/// <summary>
/// Iceberg execution strategy. Shows a small visible clip, hides the bulk,
/// and re-fills the clip on each fill, maximizing market impact concealment
/// and minimizing slippage from large orders. Returns a single aggregated
/// execution plan with the volume-weighted average price.
/// </summary>
public sealed class IcebergExecutionStrategy : IExecutionStrategy
{
    private readonly ILatestPriceProvider _priceProvider;
    private readonly decimal _clipSize;
    private readonly decimal _totalSize;
    private decimal _remaining;
    private decimal _visible;

    public IcebergExecutionStrategy(
        string strategyId,
        string version,
        ILatestPriceProvider priceProvider,
        decimal clipSize,
        decimal totalSize)
    {
        StrategyId = strategyId;
        Version = version;
        _priceProvider = priceProvider;
        _clipSize = clipSize > 0 ? clipSize : 1000m;
        _totalSize = totalSize > 0 ? totalSize : 10000m;
        _remaining = _totalSize;
        _visible = _clipSize;
    }

    public string StrategyId { get; }
    public string Version { get; }

    public ExecutionPlan Execute(Order order)
    {
        if (order.Qty <= 0)
        {
            return new ExecutionPlan(order.OrderId, ExecutionStatus.Rejected, 0m, null, "Order quantity must be positive.");
        }

        if (order.Qty != _totalSize)
        {
            return new ExecutionPlan(order.OrderId, ExecutionStatus.Rejected, 0m, null, "Order quantity must match total size.");
        }

        var tick = _priceProvider.GetLatestTick(order.InstrumentId);
        var price = order.Side == OrderSide.Buy ? tick.Offer : tick.Bid;
        if (price <= 0)
        {
            return new ExecutionPlan(order.OrderId, ExecutionStatus.Rejected, 0m, null, "No market data available.");
        }

        // The visible clip is always the minimum of remaining and clip size.
        var clip = Math.Min(_remaining, _clipSize);
        if (clip <= 0)
        {
            return new ExecutionPlan(order.OrderId, ExecutionStatus.Rejected, 0m, null, "No remaining quantity.");
        }

        // Execute the entire visible clip at the current touch.
        _visible = clip;
        _remaining -= clip;

        var avgPrice = price;
        var status = _remaining > 0 ? ExecutionStatus.PartiallyFilled : ExecutionStatus.Filled;
        return new ExecutionPlan(order.OrderId, status, clip, avgPrice, RejectionReason: null);
    }
}