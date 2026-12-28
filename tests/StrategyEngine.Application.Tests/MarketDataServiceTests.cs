// cspell:ignore EURUSD GBPUSD

using BEX.StrategyEngine.Domain;

namespace BEX.StrategyEngine.Application.Tests;

/// <summary>
/// Unit tests for <see cref="MarketDataService"/>: forwarding of ticks to the
/// <see cref="IMarketDataReactive"/> so the in-memory provider is updated.
/// </summary>
public sealed class MarketDataServiceTests
{
    [Fact]
    public async Task ProcessTick_ForwardsTickToReactive()
    {
        // Arrange
        var reactive = new RecordingMarketDataReactive();
        var service = new MarketDataService(reactive);
        var tick = new Tick("EURUSD", 1.08m, 1.09m, DateTimeOffset.UtcNow);

        // Act
        await service.ProcessTickAsync(tick, TestContext.Current.CancellationToken);

        // Assert
        var received = Assert.Single(reactive.Ticks);
        Assert.Same(tick, received);
        Assert.Equal("EURUSD", received.InstrumentId);
    }

    [Fact]
    public async Task ProcessTick_MultipleTicksPreservedInOrder()
    {
        // Arrange
        var reactive = new RecordingMarketDataReactive();
        var service = new MarketDataService(reactive);

        // Act
        await service.ProcessTickAsync(new Tick("EURUSD", 1.08m, 1.09m, DateTimeOffset.UtcNow), TestContext.Current.CancellationToken);
        await service.ProcessTickAsync(new Tick("GBPUSD", 0.77m, 0.78m, DateTimeOffset.UtcNow), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2, reactive.Ticks.Count);
        Assert.Equal("EURUSD", reactive.Ticks[0].InstrumentId);
        Assert.Equal("GBPUSD", reactive.Ticks[1].InstrumentId);
    }

    // ---- fake ----

    private sealed class RecordingMarketDataReactive : IMarketDataReactive
    {
        public List<Tick> Ticks { get; } = [];

        public void OnMarketDataUpdate(Tick tick) => Ticks.Add(tick);
    }
}
