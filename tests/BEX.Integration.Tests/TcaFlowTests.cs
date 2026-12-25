using BEX.Analytics.Application;
using BEX.Analytics.Domain;
using BEX.Integration.Tests.InMemory;

namespace BEX.Integration.Tests;

/// <summary>
/// Phase 6 tie-in: TCA recording and aggregation, driven through TcaService
/// against in-memory stores.
/// </summary>
public class TcaFlowTests
{
    private static TcaService BuildService(out InMemoryTcaRepository repo)
    {
        repo = new InMemoryTcaRepository();
        return new TcaService(repo);
    }

    [Fact]
    public async Task Record_PersistsSlippageAndShortfall()
    {
        var service = BuildService(out var repo);

        var record = await service.RecordAsync(
            "t1", "o1", "client-1", "EURUSD", 1.0780m, 1.0785m, 1_000_000m, 5m,
            TestContext.Current.CancellationToken);

        Assert.Single(repo.GetAll());
        Assert.Equal(0.0005m, record.Slippage);
        Assert.Equal(505m, record.ImplementationShortfall);
    }

    [Fact]
    public async Task SummarizeByClient_AggregatesAcrossTrades()
    {
        var service = BuildService(out _);

        await service.RecordAsync("t1", "o1", "client-1", "EURUSD", 1.0780m, 1.0785m, 1_000_000m, 5m, TestContext.Current.CancellationToken);
        await service.RecordAsync("t2", "o2", "client-1", "EURUSD", 1.0780m, 1.0775m, 500_000m, 2m, TestContext.Current.CancellationToken);

        var summary = await service.SummarizeByClientAsync("client-1", TestContext.Current.CancellationToken);

        Assert.Equal(2, summary.TradeCount);
        Assert.Equal(7m, summary.TotalCommission);
        // t1: +500 slippage + 5 commission = +505; t2: -250 slippage + 2 commission = -248.
        Assert.Equal(257m, summary.TotalImplementationShortfall);
    }

    [Fact]
    public async Task GetByClient_FiltersByClient()
    {
        var service = BuildService(out _);

        await service.RecordAsync("t1", "o1", "client-1", "EURUSD", 1.0780m, 1.0785m, 1_000_000m, 5m, TestContext.Current.CancellationToken);
        await service.RecordAsync("t2", "o2", "client-2", "EURUSD", 1.0780m, 1.0785m, 1_000_000m, 5m, TestContext.Current.CancellationToken);

        var records = await service.GetByClientAsync("client-1", TestContext.Current.CancellationToken);

        Assert.Single(records);
        Assert.Equal("t1", records[0].TradeId);
    }
}