using BEX.OMS.Domain;
using BEX.StrategyEngine.Domain;
using Xunit;

namespace BEX.Integration.Tests;

/// <summary>
/// Canary promotion: a deterministic slice of a client's traffic resolves to the canary
/// strategy/version while the rest stays on the stable one. Drives both factories
/// (quoting + execution) so the same bucketing governs every capability for a client.
/// </summary>
public class CanaryPromotionTests
{
    private static StrategyAssignment Assignment(int weight) =>
        new("c", "Spot", "mm-1", "1.0", DateTimeOffset.UnixEpoch, "mm-canary", "1.1", weight);

    [Fact]
    public void FullWeight_RoutesEveryClientToTheCanaryStrategy()
    {
        // Weight 100 means every bucket (0-99) is below the canary threshold.
        var a = Assignment(100);
        foreach (var client in new[] { "c", "client-1", "client-2", "corp-desk" })
        {
            (var id, var v) = ExecutionStrategyFactory.Pick(a, client);
            Assert.Equal("mm-canary", id);
            Assert.Equal("1.1", v);
        }
    }

    [Fact]
    public void ZeroWeight_RoutesEveryClientToTheStableStrategy()
    {
        var a = Assignment(0);
        foreach (var client in new[] { "c", "client-1", "corp-desk" })
        {
            (var id, var v) = ExecutionStrategyFactory.Pick(a, client);
            Assert.Equal("mm-1", id);
            Assert.Equal("1.0", v);
        }
    }

    [Fact]
    public void PartialWeight_IsDeterministicForAGivenClient()
    {
        // A fixed client either lands in-canary-bucket or out, but the answer is stable
        // across repeated calls — the bucket is a pure function of (clientId, class).
        var a = Assignment(50);
        var first = ExecutionStrategyFactory.Pick(a, "corp-desk");
        var second = ExecutionStrategyFactory.Pick(a, "corp-desk");
        Assert.Equal(first, second);
    }

    [Fact]
    public void QuotingAndExecutionFactories_AgreeOnTheChosenStrategy()
    {
        // Both factories route off the same Pick, so a client's quoting strategy and
        // execution strategy are always the same versioned release.
        var a = Assignment(100);
        var repo = new InMemoryStrategyAssignmentRepository(a);
        var provider = new InMemoryLatestPriceProvider();

        var quoting = new QuotingStrategyFactory(repo, new Dictionary<string, Func<IQuotingStrategy>>
        {
            ["mm-1"] = () => new MarketMakingStrategy("mm-1", "1.0", 0.0004m, provider),
            ["mm-canary"] = () => new MarketMakingStrategy("mm-canary", "1.1", 0.0006m, provider)
        });
        var execution = new ExecutionStrategyFactory(repo, new Dictionary<string, Func<IExecutionStrategy>>
        {
            ["mm-1"] = () => new TwapExecutionStrategy("mm-1", "1.0", provider),
            ["mm-canary"] = () => new TwapExecutionStrategy("mm-canary", "1.1", provider)
        });

        var q = quoting.ResolveQuotingStrategy("c", "Spot");
        var e = execution.ResolveExecutionStrategy("c", "Spot");

        Assert.Equal("mm-canary", q.StrategyId);
        Assert.Equal("mm-canary", e.StrategyId);
        Assert.Equal("1.1", q.Version);
        Assert.Equal("1.1", e.Version);
    }
}
