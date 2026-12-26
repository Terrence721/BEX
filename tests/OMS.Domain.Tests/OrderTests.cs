namespace BEX.OMS.Domain.Tests;

public sealed class OrderTests
{
    [Fact]
    public void CreateOrder_DefaultValues()
    {
        var order = new Order(
            "ORD-001",
            "CLIENT-001",
            "EURUSD",
            OrderSide.Buy,
            100000m,
            CreatedAt: default);

        Assert.Equal("ORD-001", order.OrderId);
        Assert.Equal("CLIENT-001", order.ClientId);
        // cspell:ignore EURUSD
        Assert.Equal("EURUSD", order.InstrumentId);
        Assert.Equal(OrderSide.Buy, order.Side);
        Assert.Equal(100000m, order.Qty);
        Assert.Equal(OrderType.Market, order.Type);
        Assert.Null(order.LimitPrice);
        Assert.Equal(TimeInForce.Day, order.TimeInForce);
        Assert.Equal(OrderStatus.New, order.Status);
        Assert.Equal(DateTimeOffset.UtcNow.Date, order.CreatedAt.Date);
    }

    [Fact]
    public void CreateOrder_WithLimitPrice()
    {
        var order = new Order(
            "ORD-002",
            "CLIENT-002",
            // cspell:ignore GBPUSD
            "GBPUSD",
            OrderSide.Sell,
            50000m,
            CreatedAt: default,
            Type: OrderType.Limit,
            LimitPrice: 1.2500m);

        Assert.Equal(OrderType.Limit, order.Type);
        Assert.Equal(1.2500m, order.LimitPrice);
    }

    [Fact]
    public void CreateOrder_GtcTimeInForce()
    {
        var order = new Order(
            "ORD-003",
            "CLIENT-003",
            // cspell:ignore USDJPY
            "USDJPY",
            OrderSide.Buy,
            200000m,
            TimeInForce: TimeInForce.GTC,
            CreatedAt: default);

        Assert.Equal(TimeInForce.GTC, order.TimeInForce);
    }

    [Fact]
    public void Order_Immutability()
    {
        var original = new Order(
            "ORD-001",
            "CLIENT-001",
            "EURUSD",
            OrderSide.Buy,
            100000m,
            CreatedAt: default);

        var modified = original with { Qty = 150000m };

        Assert.Equal(100000m, original.Qty);
        Assert.Equal(150000m, modified.Qty);
        Assert.NotSame(original, modified);
    }
}