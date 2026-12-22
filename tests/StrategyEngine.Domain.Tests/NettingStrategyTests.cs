using BEX.StrategyEngine.Domain;

namespace BEX.StrategyEngine.Domain.Tests;

public class NettingStrategyTests
{
    private static InMemoryLatestPriceProvider PriceProviderWith(string instrumentId, decimal bid, decimal offer)
    {
        var provider = new InMemoryLatestPriceProvider();
        provider.OnMarketDataUpdate(new Tick(instrumentId, bid, offer, DateTimeOffset.UtcNow));
        return provider;
    }

    [Fact]
    public void Execute_BuyOrder_WithNoOffsettingOrders_FillsFullQty()
    {
        var strategy = new NettingStrategy("net-1", "1.0", PriceProviderWith("EURUSD", 1.0800m, 1.0802m), Array.Empty<Order>());
        var order = new Order("ord-1", "client-1", "EURUSD", OrderSide.Buy, 1_000_000m);

        var plan = strategy.Execute(order);

        Assert.Equal("ord-1", plan.OrderId);
        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(1_000_000m, plan.ExecutedQty);
        Assert.Equal(1.0802m, plan.ExecutedPrice);
        Assert.Null(plan.RejectionReason);
    }

    [Fact]
    public void Execute_BuyOrder_WithOffsettingSellOrders_NetsResidual()
    {
        var pending = new[] { new Order("ord-p", "client-2", "EURUSD", OrderSide.Sell, 400_000m) };
        var strategy = new NettingStrategy("net-1", "1.0", PriceProviderWith("EURUSD", 1.0800m, 1.0802m), pending);
        var order = new Order("ord-1", "client-1", "EURUSD", OrderSide.Buy, 1_000_000m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(600_000m, plan.ExecutedQty);
        Assert.Equal(1.0802m, plan.ExecutedPrice);
    }

    [Fact]
    public void Execute_BuyOrder_FullyNetted_ReturnsZeroQty()
    {
        var pending = new[] { new Order("ord-p", "client-2", "EURUSD", OrderSide.Sell, 1_000_000m) };
        var strategy = new NettingStrategy("net-1", "1.0", PriceProviderWith("EURUSD", 1.0800m, 1.0802m), pending);
        var order = new Order("ord-1", "client-1", "EURUSD", OrderSide.Buy, 500_000m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(0m, plan.ExecutedQty);
        Assert.Equal("Fully netted internally.", plan.RejectionReason);
    }

    [Fact]
    public void Execute_WithNoTickForInstrument_Throws()
    {
        var strategy = new NettingStrategy("net-1", "1.0", new InMemoryLatestPriceProvider(), Array.Empty<Order>());
        var order = new Order("ord-3", "client-1", "EURUSD", OrderSide.Buy, 1_000_000m);

        Assert.Throws<InvalidOperationException>(() => strategy.Execute(order));
    }

    [Fact]
    public void Identity_ExposesConstructorValues()
    {
        var strategy = new NettingStrategy("net-1", "1.0", new InMemoryLatestPriceProvider(), Array.Empty<Order>());
        Assert.Equal("net-1", strategy.StrategyId);
        Assert.Equal("1.0", strategy.Version);
    }
}
