using System.Text.Json;
using BEX.Analytics.Domain;

namespace BEX.Analytics.Tests;

public class TcaEventTests
{
    [Fact]
    public void From_MapsAllPropertiesFromTcaRecord()
    {
        // Arrange
        var record = new TcaRecord(
            "t1",
            "o1",
            "client-1",
            "EURUSD",
            1.0780m,
            1.0785m,
            1_000_000m,
            5m,
            DateTimeOffset.UtcNow);

        // Act
        var evt = TcaEvent.From(record);

        // Assert
        Assert.Equal("t1", evt.TradeId);
        Assert.Equal("o1", evt.OrderId);
        Assert.Equal("client-1", evt.ClientId);
        Assert.Equal("EURUSD", evt.InstrumentId);
        Assert.Equal(1.0780m, evt.ArrivalPrice);
        Assert.Equal(1.0785m, evt.ExecutionPrice);
        Assert.Equal(1_000_000m, evt.Quantity);
        Assert.Equal(5m, evt.Commission);
        // SlippageBps = (ExecutionPrice - ArrivalPrice) / ArrivalPrice * 10000 ≈ 4.64
        Assert.Equal(4.64m, evt.SlippageBps, 2);
        // ImplementationShortfall = Slippage * Quantity + Commission = 0.0005 * 1_000_000 + 5 = 500 + 5 = 505
        Assert.Equal(505m, evt.ImplementationShortfall);
        // ImplementationShortfallBps = 505 / (1.0780 * 1_000_000) * 10000 ≈ 4.68
        Assert.Equal(4.68m, evt.ImplementationShortfallBps, 2);
        Assert.IsType<DateTimeOffset>(evt.AtUtc);
        Assert.Equal(record.ExecutedAt, evt.AtUtc);
    }

    [Fact]
    public void From_WithZeroSlippage_ReturnsCorrectValues()
    {
        // Arrange
        var record = new TcaRecord(
            "t2",
            "o2",
            "client-2",
            "GBPUSD",
            1.2500m,
            1.2500m,   // same price → zero slippage
            500_000m,
            0m,
            DateTimeOffset.UtcNow);

        // Act
        var evt = TcaEvent.From(record);

        // Assert
        // ImplementationShortfall = Slippage * Quantity + Commission = 0 * 500000 + 0 = 0
        Assert.Equal(0m, evt.SlippageBps);
        Assert.Equal(0m, evt.ImplementationShortfall);
        Assert.Equal(0m, evt.ImplementationShortfallBps);
    }

    [Fact]
    public void JsonPropertyNames_AreCamelCase_ThroughSerialization()
    {
        // Arrange
        var evt = new TcaEvent
        {
            TradeId = "t1",
            OrderId = "o1",
            ClientId = "c1",
            InstrumentId = "EURUSD",
            ArrivalPrice = 1.0780m,
            ExecutionPrice = 1.0785m,
            Quantity = 1_000_000m,
            Commission = 5m,
            SlippageBps = 0.464m,
            ImplementationShortfall = 500_005m,
            ImplementationShortfallBps = 0.5m,
            AtUtc = DateTimeOffset.UtcNow
        };

        // Act & Assert
        // Verify camelCase property names are set up correctly via JsonPropertyName
        var json = System.Text.Json.JsonSerializer.Serialize(evt);

        Assert.Contains("\"tradeId\":\"t1\"", json);
        Assert.Contains("\"orderId\":\"o1\"", json);
        Assert.Contains("\"clientId\":\"c1\"", json);
        Assert.Contains("\"instrumentId\":\"EURUSD\"", json);
    }
}