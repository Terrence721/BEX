using BEX.StrategyEngine.Domain;

namespace BEX.StrategyEngine.Domain.Tests;

public class CanaryStrategyPromotionTests
{
    [Fact]
    public void Assignment_WithoutCanary_HasCanaryFalse()
    {
        var a = new StrategyAssignment("c", "Spot", "mm-1", "1.0", DateTimeOffset.UnixEpoch);
        Assert.False(a.HasCanary);
    }

    [Fact]
    public void Assignment_WithCanary_HasCanaryTrue()
    {
        var a = new StrategyAssignment("c", "Spot", "mm-1", "1.0", DateTimeOffset.UnixEpoch, "mm-canary", "1.1", 10);
        Assert.True(a.HasCanary);
    }

    [Fact]
    public void Pick_WithoutCanary_ReturnsStable()
    {
        var a = new StrategyAssignment("c", "Spot", "mm-1", "1.0", DateTimeOffset.UnixEpoch);
        (string id, string v) = ExecutionStrategyFactory.Pick(a, "c");
        Assert.Equal("mm-1", id);
        Assert.Equal("1.0", v);
    }

    [Fact]
    public void Pick_WithZeroWeight_ReturnsStable()
    {
        var a = new StrategyAssignment("c", "Spot", "mm-1", "1.0", DateTimeOffset.UnixEpoch, "mm-canary", "1.1", 0);
        (string id, string v) = ExecutionStrategyFactory.Pick(a, "c");
        Assert.Equal("mm-1", id);
        Assert.Equal("1.0", v);
    }

    [Fact]
    public void Pick_DeterministicForSameClient()
    {
        var a = new StrategyAssignment("c", "Spot", "mm-1", "1.0", DateTimeOffset.UnixEpoch, "mm-canary", "1.1", 10);
        var r1 = ExecutionStrategyFactory.Pick(a, "c");
        var r2 = ExecutionStrategyFactory.Pick(a, "c");
        Assert.Equal(r1, r2);
    }

    [Fact]
    public void Pick_WithFullWeight_ReturnsCanary()
    {
        var a = new StrategyAssignment("c", "Spot", "mm-1", "1.0", DateTimeOffset.UnixEpoch, "mm-canary", "1.1", 100);
        (string id, string v) = ExecutionStrategyFactory.Pick(a, "c");
        Assert.Equal("mm-canary", id);
        Assert.Equal("1.1", v);
    }
}