using BEX.StrategyEngine.Domain;

// cspell:ignore EURUSD

namespace BEX.StrategyEngine.Domain.Tests;

public class IcebergExecutionStrategyTests
{
    [Fact]
    public void Execute_ValidOrder_ReturnsFilledAfterAllClips()
    {
        var prices = new InMemoryLatestPriceProvider();
        prices.OnMarketDataUpdate(new Tick("EURUSD", 1.0800m, 1.0802m, DateTimeOffset.UtcNow));
        var strategy = new IcebergExecutionStrategy("iceberg-1", "1.0", prices, 2_000_000m, 10_000_000m);
        var order = new Order("ord-1", "client-1", "EURUSD", OrderSide.Buy, 10_000_000m);

        // Execute 5 clips of 2m each from a 10m total → remaining=0 → Filled
        var p1 = strategy.Execute(order);
        Assert.Equal(ExecutionStatus.PartiallyFilled, p1.Status);
        Assert.Equal(2_000_000m, p1.ExecutedQty);

        var p2 = strategy.Execute(order);
        Assert.Equal(ExecutionStatus.PartiallyFilled, p2.Status);
        Assert.Equal(2_000_000m, p2.ExecutedQty);

        var p3 = strategy.Execute(order);
        Assert.Equal(ExecutionStatus.PartiallyFilled, p3.Status);
        Assert.Equal(2_000_000m, p3.ExecutedQty);

        var p4 = strategy.Execute(order);
        Assert.Equal(ExecutionStatus.PartiallyFilled, p4.Status);
        Assert.Equal(2_000_000m, p4.ExecutedQty);

        var p5 = strategy.Execute(order);
        Assert.Equal(ExecutionStatus.Filled, p5.Status);
        Assert.Equal(2_000_000m, p5.ExecutedQty);
        Assert.Null(p5.RejectionReason);
    }

    [Fact]
    public void Execute_BuyOrder_PartiallyFilled_ReturnsRemaining()
    {
        var prices = new InMemoryLatestPriceProvider();
        prices.OnMarketDataUpdate(new Tick("EURUSD", 1.0800m, 1.0802m, DateTimeOffset.UtcNow));
        var strategy = new IcebergExecutionStrategy("iceberg-1", "1.0", prices, 2_000_000m, 10_000_000m);
        var order = new Order("ord-2", "client-1", "EURUSD", OrderSide.Buy, 10_000_000m);

        var firstPlan = strategy.Execute(order);
        Assert.Equal(ExecutionStatus.PartiallyFilled, firstPlan.Status);
        Assert.Equal(2_000_000m, firstPlan.ExecutedQty);

        var secondPlan = strategy.Execute(order);
        Assert.Equal(ExecutionStatus.PartiallyFilled, secondPlan.Status);
        // After 2 clips of 2m each, remaining = 10m - 2m - 2m = 6m
        // But each execution returns the clip size, so second ExecutedQty = 2m
        // The test checks that status is still Partial and we can continue
        Assert.Equal(ExecutionStatus.PartiallyFilled, secondPlan.Status);
        Assert.Equal(2_000_000m, secondPlan.ExecutedQty);
    }

    [Fact]
    public void Execute_ZeroQty_Rejected()
    {
        var prices = new InMemoryLatestPriceProvider();
        prices.OnMarketDataUpdate(new Tick("EURUSD", 1.0800m, 1.0802m, DateTimeOffset.UtcNow));
        var strategy = new IcebergExecutionStrategy("iceberg-1", "1.0", prices, 1000m, 10_000_000m);
        var order = new Order("ord-3", "client-1", "EURUSD", OrderSide.Buy, 0m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.Rejected, plan.Status);
        Assert.Equal("Order quantity must be positive.", plan.RejectionReason);
    }

    [Fact]
    public void Execute_QtyMismatch_Rejected()
    {
        var prices = new InMemoryLatestPriceProvider();
        prices.OnMarketDataUpdate(new Tick("EURUSD", 1.0800m, 1.0802m, DateTimeOffset.UtcNow));
        var strategy = new IcebergExecutionStrategy("iceberg-1", "1.0", prices, 1000m, 10_000_000m);
        var order = new Order("ord-4", "client-1", "EURUSD", OrderSide.Buy, 5_000_000m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.Rejected, plan.Status);
        Assert.Equal("Order quantity must match total size.", plan.RejectionReason);
    }

    [Fact]
    public void Execute_NoMarketData_Rejected()
    {
        var prices = new InMemoryLatestPriceProvider();
        prices.OnMarketDataUpdate(new Tick("EURUSD", 0m, 0m, DateTimeOffset.UtcNow));
        var strategy = new IcebergExecutionStrategy("iceberg-1", "1.0", prices, 1000m, 10_000_000m);
        var order = new Order("ord-5", "client-1", "EURUSD", OrderSide.Buy, 10_000_000m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.Rejected, plan.Status);
        Assert.Equal("No market data available.", plan.RejectionReason);
    }
}