// cspell:ignore Twap

using BEX.OMS.Domain;
using BEX.StrategyEngine.Domain;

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
    public void HalfWeight_RoutesAboutHalfOfClientsToTheCanaryStrategy()
    {
        // Weight 50 means bucket < 50 → canary, i.e. exactly half the 100 buckets.
        // Over a large synthetic client population the observed canary fraction must be
        // close to 50% — a weight that silently stopped meaning "traffic share"
        // (e.g. bucketing changed to a different modulus) would fall outside this band.
        var a = Assignment(50);
        var canary = 0;
        const int clients = 10_000;
        for (var i = 0; i < clients; i++)
        {
            if (ExecutionStrategyFactory.Pick(a, $"client-{i}").StrategyId == "mm-canary")
                canary++;
        }

        var fraction = canary / (double)clients;
        Assert.InRange(fraction, 0.45, 0.55);
    }

    [Fact]
    public void OnePercentWeight_RoutesAboutOnePercentOfClientsToTheCanaryStrategy()
    {
        // The prod pipeline promotes at a 5% slice and the k8s base route ships 10%; a 1%
        // slice must be genuinely small. Bucket 0 is the only canary bucket at weight 1.
        var a = Assignment(1);
        var canary = 0;
        const int clients = 10_000;
        for (var i = 0; i < clients; i++)
        {
            if (ExecutionStrategyFactory.Pick(a, $"client-{i}").StrategyId == "mm-canary")
                canary++;
        }

        var fraction = canary / (double)clients;
        Assert.InRange(fraction, 0.0, 0.04);
    }

    [Fact]
    public void CanaryVersionSetWithZeroWeight_StaysOnStable()
    {
        // A canary strategy id alone is not enough: HasCanary additionally requires
        // weight > 0. (The zero-weight test above covers the id-less variant.)
        var a = new StrategyAssignment(
            "c", "Spot", "mm-1", "1.0", DateTimeOffset.UnixEpoch,
            "mm-canary", "1.1", 0);
        Assert.False(a.HasCanary);

        var (id, v) = ExecutionStrategyFactory.Pick(a, "client-1");
        Assert.Equal("mm-1", id);
        Assert.Equal("1.0", v);
    }

    [Fact]
    public void ResolveExecutionStrategy_UnregisteredCanaryStrategy_Throws()
    {
        // Full weight routes every client to the canary id; if that id is missing from
        // the registry the failure must be a loud, actionable error — not a null strategy
        // or an opaque request-time crash.
        var repo = new InMemoryStrategyAssignmentRepository(Assignment(100));
        var factory = new ExecutionStrategyFactory(
            repo,
            new Dictionary<string, Func<IExecutionStrategy>>
            {
                ["mm-1"] = () => new TwapExecutionStrategy("mm-1", "1.0", new InMemoryLatestPriceProvider())
            });

        var ex = Assert.Throws<InvalidOperationException>(() => factory.ResolveExecutionStrategy("c", "Spot"));
        Assert.Contains("mm-canary", ex.Message);
    }

    [Fact]
    public void GetAssignment_MissingClient_Throws()
    {
        var repo = new InMemoryStrategyAssignmentRepository(Assignment(50));

        var ex = Assert.Throws<InvalidOperationException>(() => repo.GetAssignment("someone-else", "Spot"));
        Assert.Contains("someone-else", ex.Message);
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
