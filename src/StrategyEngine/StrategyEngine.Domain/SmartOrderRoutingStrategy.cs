namespace BEX.StrategyEngine.Domain;

/// <summary>
/// Smart Order Routing (SOR) execution strategy. Splits an order across multiple
/// venues, walking the book from best price to worst, to maximize fill quality
/// (lowest average cost for buys, highest for sells) while respecting each venue's
/// available liquidity.
/// </summary>
public sealed class SmartOrderRoutingStrategy : IExecutionStrategy
{
    private readonly ILatestPriceProvider _priceProvider;
    private readonly IReadOnlyList<VenueQuote> _venues;

    public SmartOrderRoutingStrategy(
        string strategyId,
        string version,
        ILatestPriceProvider priceProvider,
        IReadOnlyList<VenueQuote> venues)
    {
        StrategyId = strategyId;
        Version = version;
        _priceProvider = priceProvider;
        _venues = venues ?? Array.Empty<VenueQuote>();
    }

    public string StrategyId { get; }
    public string Version { get; }

    public ExecutionPlan Execute(Order order)
    {
        if (order.Qty <= 0)
        {
            return new ExecutionPlan(order.OrderId, ExecutionStatus.Rejected, 0m, null, "Order quantity must be positive.");
        }

        if (_venues.Count == 0)
        {
            return new ExecutionPlan(order.OrderId, ExecutionStatus.Rejected, 0m, null, "No venues available for routing.");
        }

        // For buys, walk venues from lowest offer to highest.
        // For sells, walk venues from highest bid to lowest.
        var ranked = order.Side == OrderSide.Buy
            ? _venues.OrderBy(v => v.Offer).ThenByDescending(v => v.AvailableQty).ToList()
            : _venues.OrderByDescending(v => v.Bid).ThenByDescending(v => v.AvailableQty).ToList();

        decimal remaining = order.Qty;
        decimal totalCost = 0m;
        decimal totalQty = 0m;

        foreach (var venue in ranked)
        {
            if (remaining <= 0) break;

            var price = order.Side == OrderSide.Buy ? venue.Offer : venue.Bid;
            if (price <= 0) continue;

            var fillQty = Math.Min(remaining, venue.AvailableQty);
            if (fillQty <= 0) continue;

            totalCost += fillQty * price;
            totalQty += fillQty;
            remaining -= fillQty;
        }

        if (totalQty == 0)
        {
            return new ExecutionPlan(order.OrderId, ExecutionStatus.Rejected, 0m, null, "No venue liquidity available.");
        }

        var avgPrice = totalCost / totalQty;
        var status = remaining > 0 ? ExecutionStatus.PartiallyFilled : ExecutionStatus.Filled;

        return new ExecutionPlan(order.OrderId, status, totalQty, avgPrice, RejectionReason: null);
    }
}

/// <summary>
/// A venue's current quote and available liquidity for routing decisions.
/// </summary>
public sealed record VenueQuote(string VenueId, decimal Bid, decimal Offer, decimal AvailableQty);
