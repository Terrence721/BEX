// cSpell:ignore EURUSD GBPUSD

using BEX.Analytics.Application;
using BEX.Analytics.Domain;

namespace BEX.Analytics.Application.Tests;

public class TcaServiceTests
{
    private readonly InMemoryTcaRepository _repo = new();
    private readonly TcaService _sut;

    public TcaServiceTests() => _sut = new TcaService(_repo);

    [Fact]
    public async Task RecordAsync_ValidInputs_ReturnsRecord()
    {
        var record = await _sut.RecordAsync("t1", "o1", "c1", "EURUSD", 1.08m, 1.078m, 1000m, 5m,
            TestContext.Current.CancellationToken);
        Assert.Equal("t1", record.TradeId);
        Assert.Equal("c1", record.ClientId);
        Assert.Equal("EURUSD", record.InstrumentId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RecordAsync_BlankTradeId_Throws(string tradeId)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _sut.RecordAsync(tradeId, "o1", "c1", "EURUSD", 1.08m, 1.078m, 1000m, 5m,
                TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RecordAsync_BlankOrderId_Throws(string orderId)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _sut.RecordAsync("t1", orderId, "c1", "EURUSD", 1.08m, 1.078m, 1000m, 5m,
                TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RecordAsync_BlankClientId_Throws(string clientId)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _sut.RecordAsync("t1", "o1", clientId, "EURUSD", 1.08m, 1.078m, 1000m, 5m,
                TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RecordAsync_BlankInstrumentId_Throws(string instrumentId)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _sut.RecordAsync("t1", "o1", "c1", instrumentId, 1.08m, 1.078m, 1000m, 5m,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SummarizeByClientAsync_NoRecords_ReturnsZeroSummary()
    {
        var summary = await _sut.SummarizeByClientAsync("c1", TestContext.Current.CancellationToken);
        Assert.Equal(0, summary.TradeCount);
        Assert.Equal(0m, summary.TotalImplementationShortfall);
    }

    [Fact]
    public async Task SummarizeByClientAsync_WithRecords_Aggregates()
    {
        await _sut.RecordAsync("t1", "o1", "c1", "EURUSD", 1.08m, 1.078m, 1000m, 5m,
            TestContext.Current.CancellationToken);
        await _sut.RecordAsync("t2", "o2", "c1", "EURUSD", 1.09m, 1.085m, 500m, 2m,
            TestContext.Current.CancellationToken);
        var summary = await _sut.SummarizeByClientAsync("c1", TestContext.Current.CancellationToken);
        Assert.Equal(2, summary.TradeCount);
        Assert.Equal(7m, summary.TotalCommission);
    }

    [Fact]
    public async Task SummarizeByInstrumentAsync_GroupsByInstrument()
    {
        await _sut.RecordAsync("t1", "o1", "c1", "EURUSD", 1.08m, 1.078m, 1000m, 5m,
            TestContext.Current.CancellationToken);
        await _sut.RecordAsync("t2", "o2", "c2", "GBPUSD", 1.27m, 1.268m, 500m, 2m,
            TestContext.Current.CancellationToken);
        var summary = await _sut.SummarizeByInstrumentAsync("GBPUSD", TestContext.Current.CancellationToken);
        Assert.Equal(1, summary.TradeCount);
    }

    [Fact]
    public async Task GetByClientAsync_ReturnsClientRecords()
    {
        await _sut.RecordAsync("t1", "o1", "c1", "EURUSD", 1.08m, 1.078m, 1000m, 5m,
            TestContext.Current.CancellationToken);
        await _sut.RecordAsync("t2", "o2", "c2", "EURUSD", 1.09m, 1.085m, 500m, 2m,
            TestContext.Current.CancellationToken);
        var records = await _sut.GetByClientAsync("c1", TestContext.Current.CancellationToken);
        Assert.Single(records);
    }
}