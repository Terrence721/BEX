// cSpell:ignore EURUSD Vwap
using BEX.StrategyEngine.Domain;

namespace BEX.StrategyEngine.Domain.Tests;

public class VwapExecutionStrategyTests
{
    private static (VwapExecutionStrategy Strategy, InMemoryLatestPriceProvider Prices) StrategyWith(
        params decimal[] weights)
    {
        var prices = new InMemoryLatestPriceProvider();
        prices.OnMarketDataUpdate(new Tick("EURUSD", 1.0800m, 1.0802m, DateTimeOffset.UtcNow));
        return (new VwapExecutionStrategy("vwap-1", "1.0", prices, weights), prices);
    }

    [Fact]
    public void Execute_BuyOrder_FillsAtTouchPrice()
    {
        var (strategy, _) = StrategyWith(0.5m, 0.5m);
        var order = new Order("ord-1", "client-1", "EURUSD", OrderSide.Buy, 1_000_000m);

        var plan = strategy.Execute(order);

        Assert.Equal("ord-1", plan.OrderId);
        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(1_000_000m, plan.ExecutedQty);
        Assert.Equal(1.0802m, plan.ExecutedPrice); // offer
        Assert.Null(plan.RejectionReason);
    }

    [Fact]
    public void Execute_SellOrder_FillsAtTouchPrice()
    {
        var (strategy, _) = StrategyWith(0.3m, 0.7m);
        var order = new Order("ord-2", "client-1", "EURUSD", OrderSide.Sell, 2_000_000m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(2_000_000m, plan.ExecutedQty);
        Assert.Equal(1.0800m, plan.ExecutedPrice); // bid
        Assert.Null(plan.RejectionReason);
    }

    [Fact]
    public void Execute_ZeroWeight_Skipped()
    {
        var (strategy, _) = StrategyWith(0.5m, 0m, 0.5m);
        var order = new Order("ord-3", "client-1", "EURUSD", OrderSide.Buy, 800_000m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(800_000m, plan.ExecutedQty);
        Assert.Equal(1.0802m, plan.ExecutedPrice);
        Assert.Null(plan.RejectionReason);
    }

    [Fact]
    public void Execute_NoWeights_DefaultsToUniform()
    {
        var prices = new InMemoryLatestPriceProvider();
        prices.OnMarketDataUpdate(new Tick("EURUSD", 1.0800m, 1.0802m, DateTimeOffset.UtcNow));
        var strategy = new VwapExecutionStrategy("vwap-1", "1.0", prices, Array.Empty<decimal>());
        var order = new Order("ord-4", "client-1", "EURUSD", OrderSide.Buy, 500_000m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(500_000m, plan.ExecutedQty);
        Assert.Equal(1.0802m, plan.ExecutedPrice);
        Assert.Null(plan.RejectionReason);
    }

    [Fact]
    public void Execute_ZeroQty_Rejected()
    {
        var (strategy, _) = StrategyWith(0.25m, 0.75m);
        var order = new Order("ord-5", "client-1", "EURUSD", OrderSide.Buy, 0m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.Rejected, plan.Status);
        Assert.Equal("Order quantity must be positive.", plan.RejectionReason);
    }

    [Fact]
    public void Execute_NoMarketData_Rejected()
    {
        var prices = new InMemoryLatestPriceProvider();
        prices.OnMarketDataUpdate(new Tick("EURUSD", 0m, 0m, DateTimeOffset.UtcNow));
        var strategy = new VwapExecutionStrategy("vwap-1", "1.0", prices, new[] { 0.5m });
        var order = new Order("ord-6", "client-1", "EURUSD", OrderSide.Buy, 1_000_000m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.Rejected, plan.Status);
        Assert.Equal("No market data available.", plan.RejectionReason);
    }
}