namespace BEX.StrategyEngine.Domain;

/// <summary>
/// Netting execution strategy. Offsets an incoming order against a set of pending
/// orders on the opposite side of the same instrument, executing only the residual
/// quantity that cannot be netted internally.
/// </summary>
public sealed class NettingStrategy : IExecutionStrategy
{
    private readonly ILatestPriceProvider _priceProvider;
    private readonly IReadOnlyList<Order> _pendingOrders;

    public NettingStrategy(
        string strategyId,
        string version,
        ILatestPriceProvider priceProvider,
        IReadOnlyList<Order> pendingOrders)
    {
        StrategyId = strategyId;
        Version = version;
        _priceProvider = priceProvider;
        _pendingOrders = pendingOrders ?? Array.Empty<Order>();
    }

    public string StrategyId { get; }
    public string Version { get; }

    public ExecutionPlan Execute(Order order)
    {
        var tick = _priceProvider.GetLatestTick(order.InstrumentId);
        var price = order.Side == OrderSide.Buy ? tick.Offer : tick.Bid;

        // Sum opposite-side pending quantities on the same instrument.
        var oppositeSide = order.Side == OrderSide.Buy ? OrderSide.Sell : OrderSide.Buy;
        var offsettingQty = _pendingOrders
            .Where(o => o.InstrumentId == order.InstrumentId && o.Side == oppositeSide)
            .Sum(o => o.Qty);

        var residual = order.Qty - offsettingQty;
        if (residual <= 0)
        {
            return new ExecutionPlan(order.OrderId, ExecutionStatus.Filled, 0m, price, "Fully netted internally.");
        }

        return new ExecutionPlan(order.OrderId, ExecutionStatus.Filled, residual, price, RejectionReason: null);
    }
}
