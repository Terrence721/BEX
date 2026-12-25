using BEX.StrategyEngine.Domain;

namespace BEX.StrategyEngine.Domain.Tests;

public class LastLookExecutionStrategyTests
{
    [Fact]
    public void Execute_MismatchedClient_Rejected()
    {
        var prices = new InMemoryLatestPriceProvider();
        prices.OnMarketDataUpdate(new Tick("EURUSD", 1.0800m, 1.0802m, DateTimeOffset.UtcNow));
        var strategy = new LastLookExecutionStrategy("lastlook-1", "1.0", prices, TimeSpan.FromSeconds(5), 0.0001m, "client-a", "EURUSD");
        var order = new Order("ord-1", "client-b", "EURUSD", OrderSide.Buy, 1_000_000m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.Rejected, plan.Status);
        Assert.Equal("Invalid client/instrument for this strategy instance.", plan.RejectionReason);
    }

    [Fact]
    public void Execute_MismatchedInstrument_Rejected()
    {
        var prices = new InMemoryLatestPriceProvider();
        prices.OnMarketDataUpdate(new Tick("EURUSD", 1.0800m, 1.0802m, DateTimeOffset.UtcNow));
        var strategy = new LastLookExecutionStrategy("lastlook-1", "1.0", prices, TimeSpan.FromSeconds(5), 0.0001m, "client-a", "EURUSD");
        var order = new Order("ord-1", "client-b", "EURUSD", OrderSide.Buy, 1_000_000m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.Rejected, plan.Status);
        Assert.Equal("Invalid client/instrument for this strategy instance.", plan.RejectionReason);
    }

    [Fact]
    public void Execute_ValidOrder_ReturnsFilled()
    {
        var prices = new InMemoryLatestPriceProvider();
        prices.OnMarketDataUpdate(new Tick("EURUSD", 1.0800m, 1.0802m, DateTimeOffset.UtcNow));
        var strategy = new LastLookExecutionStrategy("lastlook-1", "1.0", prices, TimeSpan.FromSeconds(5), 0.0001m, "client-a", "EURUSD");
        var order = new Order("ord-1", "client-a", "EURUSD", OrderSide.Buy, 1_000_000m);

        var plan = strategy.Execute(order);

        Assert.Equal("ord-1", plan.OrderId);
        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(1_000_000m, plan.ExecutedQty);
        Assert.Equal(1.0802m, plan.ExecutedPrice);
        Assert.Null(plan.RejectionReason);
    }

    [Fact]
    public void Execute_ZeroQty_Rejected()
    {
        var prices = new InMemoryLatestPriceProvider();
        prices.OnMarketDataUpdate(new Tick("EURUSD", 1.0800m, 1.0802m, DateTimeOffset.UtcNow));
        var strategy = new LastLookExecutionStrategy("lastlook-1", "1.0", prices, TimeSpan.FromSeconds(5), 0.0001m, "client-a", "EURUSD");
        var order = new Order("ord-2", "client-a", "EURUSD", OrderSide.Buy, 0m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.Rejected, plan.Status);
        Assert.Equal("Order quantity must be positive.", plan.RejectionReason);
    }

    [Fact]
    public void IsQuoteValid_WithinWindow_ReturnsTrue()
    {
        var prices = new InMemoryLatestPriceProvider();
        prices.OnMarketDataUpdate(new Tick("EURUSD", 1.0800m, 1.0802m, DateTimeOffset.UtcNow));
        var strategy = new LastLookExecutionStrategy("lastlook-1", "1.0", prices, TimeSpan.FromSeconds(5), 0.0001m, "client-a", "EURUSD");
        var order = new Order("ord-1", "client-a", "EURUSD", OrderSide.Buy, 1_000_000m);
        strategy.Execute(order);

        Assert.True(strategy.IsQuoteValid());
    }

    [Fact]
    public void IsQuoteValid_OutsideWindow_ReturnsFalse()
    {
        var prices = new InMemoryLatestPriceProvider();
        prices.OnMarketDataUpdate(new Tick("EURUSD", 1.0800m, 1.0802m, DateTimeOffset.UtcNow));
        var strategy = new LastLookExecutionStrategy("lastlook-1", "1.0", prices, TimeSpan.FromSeconds(1), 0.0001m, "client-a", "EURUSD");
        var order = new Order("ord-1", "client-a", "EURUSD", OrderSide.Buy, 1_000_000m);
        strategy.Execute(order);

        // Wait past the hold window
        Thread.Sleep(2000);

        Assert.False(strategy.IsQuoteValid());
    }

    [Fact]
    public void CancelQuote_EmptiesQuoteQty()
    {
        var prices = new InMemoryLatestPriceProvider();
        prices.OnMarketDataUpdate(new Tick("EURUSD", 1.0800m, 1.0802m, DateTimeOffset.UtcNow));
        var strategy = new LastLookExecutionStrategy("lastlook-1", "1.0", prices, TimeSpan.FromSeconds(5), 0.0001m, "client-a", "EURUSD");
        var order = new Order("ord-1", "client-a", "EURUSD", OrderSide.Buy, 1_000_000m);
        strategy.Execute(order);

        strategy.CancelQuote();

        Assert.False(strategy.IsQuoteValid());
    }
}