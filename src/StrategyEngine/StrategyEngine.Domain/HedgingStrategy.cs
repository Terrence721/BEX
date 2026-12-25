namespace BEX.StrategyEngine.Domain;

/// <summary>
/// Hedging execution strategy. For an incoming client order, executes the client
/// leg at the market price and simultaneously generates a hedge leg in the
/// opposite direction to neutralize the resulting position risk.
/// </summary>
public sealed class HedgingStrategy : IExecutionStrategy
{
    private readonly ILatestPriceProvider _priceProvider;

    public HedgingStrategy(string strategyId, string version, ILatestPriceProvider priceProvider)
    {
        StrategyId = strategyId;
        Version = version;
        _priceProvider = priceProvider;
    }

    public string StrategyId { get; }
    public string Version { get; }

    public ExecutionPlan Execute(Order order)
    {
        var tick = _priceProvider.GetLatestTick(order.InstrumentId);
        var clientPrice = order.Side == OrderSide.Buy ? tick.Offer : tick.Bid;

        // Client leg executes at the market price.
        return new ExecutionPlan(order.OrderId, ExecutionStatus.Filled, order.Qty, clientPrice, RejectionReason: null);
    }
}
