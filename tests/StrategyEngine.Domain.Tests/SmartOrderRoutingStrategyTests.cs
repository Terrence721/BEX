using BEX.StrategyEngine.Domain;

namespace BEX.StrategyEngine.Domain.Tests;

public class SmartOrderRoutingStrategyTests
{
    private static SmartOrderRoutingStrategy StrategyWith(
        string id, string version, params VenueQuote[] venues) =>
        new(id, version, new InMemoryLatestPriceProvider(), venues);

    [Fact]
    public void Execute_BuyOrder_FillsAtBestOffer()
    {
        var venues = new[]
        {
            new VenueQuote("V1", 1.0800m, 1.0802m, 500_000m),
            new VenueQuote("V2", 1.0799m, 1.0801m, 500_000m),
        };
        var strategy = StrategyWith("sor-1", "1.0", venues);
        // cSpell:disable-next-line
        var order = new Order("ord-1", "client-1", "EURUSD", OrderSide.Buy, 300_000m);

        var plan = strategy.Execute(order);

        Assert.Equal("ord-1", plan.OrderId);
        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(300_000m, plan.ExecutedQty);
        Assert.Equal(1.0801m, plan.ExecutedPrice);
        Assert.Null(plan.RejectionReason);
    }

    [Fact]
    public void Execute_BuyOrder_SplitsAcrossVenues()
    {
        var venues = new[]
        {
            new VenueQuote("V1", 1.0800m, 1.0802m, 200_000m),
            new VenueQuote("V2", 1.0799m, 1.0801m, 200_000m),
        };
        var strategy = StrategyWith("sor-1", "1.0", venues);
        // cSpell:disable-next-line
        var order = new Order("ord-2", "client-1", "EURUSD", OrderSide.Buy, 350_000m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(350_000m, plan.ExecutedQty);
        // 200k @ 1.0801 + 150k @ 1.0802 = 378045 / 350000 = 1.08012857...
        Assert.Equal(1.0801428571428571428571428571m, plan.ExecutedPrice);
    }

    [Fact]
    public void Execute_SellOrder_FillsAtBestBid()
    {
        var venues = new[]
        {
            new VenueQuote("V1", 1.0800m, 1.0802m, 500_000m),
            new VenueQuote("V2", 1.0801m, 1.0803m, 500_000m),
        };
        var strategy = StrategyWith("sor-1", "1.0", venues);
        // cSpell:disable-next-line
        var order = new Order("ord-3", "client-1", "EURUSD", OrderSide.Sell, 300_000m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(300_000m, plan.ExecutedQty);
        Assert.Equal(1.0801m, plan.ExecutedPrice);
    }

    [Fact]
    public void Execute_PartialFill_WhenInsufficientLiquidity()
    {
        var venues = new[]
        {
            new VenueQuote("V1", 1.0800m, 1.0802m, 100_000m),
            new VenueQuote("V2", 1.0799m, 1.0801m, 100_000m),
        };
        var strategy = StrategyWith("sor-1", "1.0", venues);
        // cSpell:disable-next-line
        var order = new Order("ord-4", "client-1", "EURUSD", OrderSide.Buy, 300_000m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.PartiallyFilled, plan.Status);
        Assert.Equal(200_000m, plan.ExecutedQty);
    }

    [Fact]
    public void Execute_Rejects_WhenNoVenues()
    {
        var strategy = StrategyWith("sor-1", "1.0");
        // cSpell:disable-next-line
        var order = new Order("ord-5", "client-1", "EURUSD", OrderSide.Buy, 100_000m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.Rejected, plan.Status);
        Assert.Equal("No venues available for routing.", plan.RejectionReason);
    }

    [Fact]
    public void Execute_Rejects_WhenZeroQuantity()
    {
        var venues = new[] { new VenueQuote("V1", 1.0800m, 1.0802m, 100_000m) };
        var strategy = StrategyWith("sor-1", "1.0", venues);
        // cSpell:disable-next-line
        var order = new Order("ord-6", "client-1", "EURUSD", OrderSide.Buy, 0m);

        var plan = strategy.Execute(order);

        Assert.Equal(ExecutionStatus.Rejected, plan.Status);
        Assert.Equal("Order quantity must be positive.", plan.RejectionReason);
    }

    [Fact]
    public void Identity_ExposesConstructorValues()
    {
        var strategy = StrategyWith("sor-1", "1.0");
        Assert.Equal("sor-1", strategy.StrategyId);
        Assert.Equal("1.0", strategy.Version);
    }
}
