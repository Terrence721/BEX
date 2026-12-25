using BEX.Analytics.Domain;

// cspell:ignore EURUSD GBPUSD

namespace BEX.Analytics.Tests;

/// <summary>
/// Domain-model tests for TcaRecord itself — the computed properties and the
/// ExecutedAt fallback that the service-level TcaTests only exercise in passing.
/// </summary>
public sealed class TcaRecordTests
{
    [Fact]
    public void TcaRecord_DefaultValues()
    {
        var record = new TcaRecord(
            "t1", "o1", "client-1", "EURUSD",
            ArrivalPrice: 1.0780m, ExecutionPrice: 1.0785m,
            Quantity: 1_000_000m, Commission: 5m,
            ExecutedAtUtc: new DateTimeOffset(2026, 1, 15, 12, 30, 0, TimeSpan.Zero));

        Assert.Equal("t1", record.TradeId);
        Assert.Equal("o1", record.OrderId);
        Assert.Equal("client-1", record.ClientId);
        Assert.Equal("EURUSD", record.InstrumentId);
        Assert.Equal(1.0780m, record.ArrivalPrice);
        Assert.Equal(1.0785m, record.ExecutionPrice);
        Assert.Equal(1_000_000m, record.Quantity);
        Assert.Equal(5m, record.Commission);
        Assert.Equal(new DateTimeOffset(2026, 1, 15, 12, 30, 0, TimeSpan.Zero), record.ExecutedAtUtc);
    }

    [Fact]
    public void TcaRecord_ExecutedAt_DefaultsToUtcNow_WhenNotSupplied()
    {
        var before = DateTimeOffset.UtcNow;
        var record = new TcaRecord("t1", "o1", "c", "EURUSD", 1m, 1m, 1m, 0m, default);
        var after = DateTimeOffset.UtcNow;

        Assert.InRange(record.ExecutedAt, before, after);
    }

    [Fact]
    public void TcaRecord_ExecutedAt_ExplicitValue_IsPreserved()
    {
        var executedAt = new DateTimeOffset(2026, 1, 15, 12, 30, 0, TimeSpan.Zero);
        var record = new TcaRecord("t1", "o1", "c", "EURUSD", 1m, 1m, 1m, 0m, executedAt);

        Assert.Equal(executedAt, record.ExecutedAt);
        Assert.Equal(executedAt, record.ExecutedAtUtc);
    }

    [Fact]
    public void TcaRecord_Slippage_And_Bps()
    {
        // cspell:ignore GBPUSD
        var record = new TcaRecord(
            "t1", "o1", "c", "GBPUSD",
            ArrivalPrice: 2.0000m, ExecutionPrice: 2.0010m,
            Quantity: 1_000_000m, Commission: 25m,
            ExecutedAtUtc: DateTimeOffset.UtcNow);

        Assert.Equal(0.0010m, record.Slippage);
        Assert.Equal(5m, record.SlippageBps); // 0.001 / 2.0 × 10000
    }

    [Fact]
    public void TcaRecord_ImplementationShortfall_And_Bps()
    {
        // cspell:ignore GBPUSD
        var record = new TcaRecord(
            "t1", "o1", "c", "GBPUSD",
            ArrivalPrice: 2.0000m, ExecutionPrice: 2.0010m,
            Quantity: 1_000_000m, Commission: 25m,
            ExecutedAtUtc: DateTimeOffset.UtcNow);

        Assert.Equal(1025m, record.ImplementationShortfall);          // 0.001 × 1e6 + 25
        Assert.Equal(5.125m, record.ImplementationShortfallBps);     // 1025 / 2e6 × 10000
    }

    [Fact]
    public void TcaRecord_ImplementationShortfallBps_ZeroArrivalNotional_ReturnsZero()
    {
        // ArrivalPrice × Quantity == 0 → bps is 0, same guard as SlippageBps.
        var record = new TcaRecord("t1", "o1", "c", "EURUSD", 0m, 1m, 1_000_000m, 5m, DateTimeOffset.UtcNow);

        Assert.Equal(1_000_005m, record.ImplementationShortfall);     // 1 × 1e6 + 5 — the raw value still computes
        Assert.Equal(0m, record.ImplementationShortfallBps);
        Assert.Equal(0m, record.SlippageBps);
    }

    [Fact]
    public void TcaRecord_ValueEquality_DistinguishesRecords()
    {
        var executedAt = new DateTimeOffset(2026, 1, 15, 12, 30, 0, TimeSpan.Zero);
        var t1 = new TcaRecord("t1", "o1", "c", "EURUSD", 1m, 1m, 100m, 5m, executedAt);
        var t2 = new TcaRecord("t2", "o2", "c", "GBPUSD", 2m, 2m, 200m, 10m, executedAt);

        Assert.NotEqual(t1, t2);
        // Same fields → same record (explicit ExecutedAtUtc so ExecutedAt matches too).
        Assert.Equal(t1, new TcaRecord("t1", "o1", "c", "EURUSD", 1m, 1m, 100m, 5m, executedAt));
    }

    [Fact]
    public void TcaRecord_Immutability()
    {
        var executedAt = new DateTimeOffset(2026, 1, 15, 12, 30, 0, TimeSpan.Zero);
        var original = new TcaRecord("t1", "o1", "c", "EURUSD", 1m, 1.0005m, 1_000_000m, 5m, executedAt);

        var updated = original with { Commission = 10m };

        Assert.Equal(5m, original.Commission);
        Assert.Equal(10m, updated.Commission);
        Assert.NotSame(original, updated);
    }
}
