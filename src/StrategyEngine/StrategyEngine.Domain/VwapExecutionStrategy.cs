// cspell:ignore Vwap

namespace BEX.StrategyEngine.Domain;

/// <summary>
/// Volume-weighted average price execution strategy. Slices a parent order
/// weighted to a supplied volume curve, executing each slice at the prevailing
/// touch price, and returns a single aggregated execution plan with the
/// volume-weighted average price.
/// </summary>
public sealed class VwapExecutionStrategy : IExecutionStrategy
{
    private readonly ILatestPriceProvider _priceProvider;
    private readonly IReadOnlyList<decimal> _volumeWeights;

    public VwapExecutionStrategy(
        string strategyId,
        string version,
        ILatestPriceProvider priceProvider,
        IReadOnlyList<decimal> volumeWeights)
    {
        StrategyId = strategyId;
        Version = version;
        _priceProvider = priceProvider;
        _volumeWeights = volumeWeights is { Count: > 0 } ? volumeWeights : new[] { 1m };
    }

    public string StrategyId { get; }
    public string Version { get; }

    public ExecutionPlan Execute(Order order)
    {
        if (order.Qty <= 0)
        {
            return new ExecutionPlan(order.OrderId, ExecutionStatus.Rejected, 0m, null, "Order quantity must be positive.");
        }

        var tick = _priceProvider.GetLatestTick(order.InstrumentId);
        var price = order.Side == OrderSide.Buy ? tick.Offer : tick.Bid;
        if (price <= 0)
        {
            return new ExecutionPlan(order.OrderId, ExecutionStatus.Rejected, 0m, null, "No market data available.");
        }

        // The volume weights describe the participation curve; with a single
        // touch price the realized VWAP equals the touch price, but the slice
        // math keeps the curve semantics for later multi-touch refinement.
        decimal totalWeight = 0m;
        foreach (var w in _volumeWeights)
        {
            totalWeight += w > 0 ? w : 0m;
        }
        if (totalWeight <= 0)
        {
            totalWeight = 1m;
        }

        decimal totalQty = 0m;
        decimal totalCost = 0m;
        foreach (var w in _volumeWeights)
        {
            if (w <= 0)
            {
                continue;
            }
            var sliceQty = order.Qty * (w / totalWeight);
            totalQty += sliceQty;
            totalCost += sliceQty * price;
        }

        if (totalQty == 0)
        {
            return new ExecutionPlan(order.OrderId, ExecutionStatus.Rejected, 0m, null, "No executable volume.");
        }

        var avgPrice = totalCost / totalQty;
        return new ExecutionPlan(order.OrderId, ExecutionStatus.Filled, totalQty, avgPrice, RejectionReason: null);
    }
}