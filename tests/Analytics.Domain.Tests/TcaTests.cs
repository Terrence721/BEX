using BEX.Analytics.Application;
using BEX.Analytics.Domain;
using BEX.Analytics.Infrastructure;

// cspell:ignore EURUSD

namespace BEX.Analytics.Tests;

public class TcaTests
{
    [Fact]
    public async Task Record_ComputesSlippageAndShortfall()
    {
        var repo = new InMemoryTcaRepository();
        var svc = new TcaService(repo);

        var record = await svc.RecordAsync("t1", "o1", "client-1", "EURUSD", 1.0780m, 1.0785m, 1_000_000m, 5m, TestContext.Current.CancellationToken);

        Assert.Equal(0.0005m, record.Slippage);
        Assert.Equal(500m + 5m, record.ImplementationShortfall);
        Assert.Equal(4.64m, record.SlippageBps, 2);
    }

    [Fact]
    public async Task SummarizeByClient_Aggregates()
    {
        var repo = new InMemoryTcaRepository();
        var svc = new TcaService(repo);

        await svc.RecordAsync("t1", "o1", "client-1", "EURUSD", 1.0780m, 1.0785m, 1_000_000m, 5m, TestContext.Current.CancellationToken);
        await svc.RecordAsync("t2", "o2", "client-1", "EURUSD", 1.0780m, 1.0775m, 500_000m, 2m, TestContext.Current.CancellationToken);

        var summary = await svc.SummarizeByClientAsync("client-1", TestContext.Current.CancellationToken);
        Assert.Equal(2, summary.TradeCount);
        Assert.Equal(7m, summary.TotalCommission);
    }

    [Fact]
    public void SlippageBps_ZeroArrivalPrice_ReturnsZero()
    {
        var r = new TcaRecord("t", "o", "c", "EURUSD", 0m, 1m, 1m, 0m, DateTimeOffset.UtcNow);
        Assert.Equal(0m, r.SlippageBps);
    }
}