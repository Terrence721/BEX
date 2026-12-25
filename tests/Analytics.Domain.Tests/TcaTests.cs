using BEX.Analytics.Application;
using BEX.Analytics.Domain;
using BEX.Analytics.Infrastructure;
using BEX.Analytics.Infrastructure.Publishers;

// cspell:ignore EURUSD GBPUSD USDJPY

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

    [Fact]
    public async Task RecordAsync_PersistsInRepository()
    {
        var repo = new InMemoryTcaRepository();
        var svc = new TcaService(repo);

        var record = await svc.RecordAsync(
            "t1", "o1", "client-1", "EURUSD", 1.0780m, 1.0785m, 1_000_000m, 5m,
            TestContext.Current.CancellationToken);

        var all = repo.GetAll();
        Assert.Single(all);
        Assert.Equal("t1", all[0].TradeId);
        Assert.Equal(record, all[0]);
    }

    [Fact]
    public async Task RecordAsync_PublishesTcaEvent()
    {
        var publisher = new InMemoryTcaEventPublisher();
        var repo = new InMemoryTcaRepository();
        var svc = new TcaService(repo, publisher);

        await svc.RecordAsync(
            "t1", "o1", "client-1", "EURUSD", 1.0780m, 1.0785m, 1_000_000m, 5m,
            TestContext.Current.CancellationToken);

        Assert.Single(publisher.Published);
        Assert.Equal("t1", publisher.Published[0].TradeId);
        Assert.Equal(4.64m, publisher.Published[0].SlippageBps, 2);
    }

    [Fact]
    public async Task RecordAsync_WithoutPublisher_DoesNotThrow()
    {
        var repo = new InMemoryTcaRepository();
        var svc = new TcaService(repo);

        var record = await svc.RecordAsync(
            "t1", "o1", "client-1", "EURUSD", 1.0780m, 1.0785m, 1_000_000m, 5m,
            TestContext.Current.CancellationToken);

        Assert.NotNull(record);
    }

    [Fact]
    public async Task GetByClient_ReturnsOnlyMatchingClient()
    {
        var repo = new InMemoryTcaRepository();
        var svc = new TcaService(repo);

        await svc.RecordAsync("t1", "o1", "client-1", "EURUSD", 1.0780m, 1.0785m, 1_000_000m, 5m, TestContext.Current.CancellationToken);
        await svc.RecordAsync("t2", "o2", "client-2", "GBPUSD", 1.2500m, 1.2510m, 500_000m, 2m, TestContext.Current.CancellationToken);
        await svc.RecordAsync("t3", "o3", "client-1", "USDJPY", 148.00m, 147.90m, 2_000_000m, 8m, TestContext.Current.CancellationToken);

        var byClient = await svc.GetByClientAsync("client-1", TestContext.Current.CancellationToken);
        Assert.Equal(2, byClient.Count);
        Assert.All(byClient, r => Assert.Equal("client-1", r.ClientId));
    }

    [Fact]
    public async Task SummarizeByInstrument_Aggregates()
    {
        var repo = new InMemoryTcaRepository();
        var svc = new TcaService(repo);

        await svc.RecordAsync("t1", "o1", "client-1", "EURUSD", 1.0780m, 1.0785m, 1_000_000m, 5m, TestContext.Current.CancellationToken);
        await svc.RecordAsync("t2", "o2", "client-2", "EURUSD", 1.0780m, 1.0775m, 500_000m, 2m, TestContext.Current.CancellationToken);

        var summary = await svc.SummarizeByInstrumentAsync("EURUSD", TestContext.Current.CancellationToken);
        Assert.Equal("EURUSD", summary.Key);
        Assert.Equal(2, summary.TradeCount);
        Assert.Equal(7m, summary.TotalCommission);
        Assert.InRange(summary.AverageSlippageBps, 0m, 10m);
    }

    [Fact]
    public async Task SummarizeByClient_NoRecords_ReturnsEmptySummary()
    {
        var repo = new InMemoryTcaRepository();
        var svc = new TcaService(repo);

        var summary = await svc.SummarizeByClientAsync("unknown-client", TestContext.Current.CancellationToken);

        Assert.Equal("unknown-client", summary.Key);
        Assert.Equal(0, summary.TradeCount);
        Assert.Equal(0m, summary.AverageSlippageBps);
        Assert.Equal(0m, summary.TotalImplementationShortfall);
        Assert.Equal(0m, summary.TotalCommission);
    }
}