using BEX.Risk.Application;
using BEX.Risk.Domain;
using BEX.Integration.Tests.InMemory;

namespace BEX.Integration.Tests;

/// <summary>
/// Phase 5.2 tie-in: Basel III standardized capital math and the risk-breach
/// monitor/acknowledge lifecycle, driven through the RiskService against in-memory stores.
/// </summary>
public class RiskCapitalAndBreachTests
{
    private static RiskService BuildService(out InMemoryRiskBreachRepository breaches)
    {
        var checkRepo = new InMemoryRiskCheckRepository();
        var limitRepo = new InMemoryRiskLimitRepository();
        breaches = new InMemoryRiskBreachRepository();
        return new RiskService(checkRepo, limitRepo, breaches);
    }

    [Fact]
    public async Task CalculateCapital_AppliesRwaTimesEightPercentMinimumRatio()
    {
        var service = BuildService(out _);

        var capital = await service.CalculateCapitalAsync(
            "client-1", exposureAtDefault: 10_000_000m, riskWeight: BaselIIIRiskWeights.Corporate,
            TestContext.Current.CancellationToken);

        // RWA = EAD × risk weight; required capital = RWA × 8%.
        Assert.Equal(10_000_000m, capital.RiskWeightedAssets);
        Assert.Equal(800_000m, capital.RequiredCapital);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("0.2", 2_000_000)]
    [InlineData("0.5", 5_000_000)]
    [InlineData("0.75", 7_500_000)]
    [InlineData("1", 10_000_000)]
    public async Task CalculateCapital_EachRiskWeightBandYieldsTheExpectedRwa(string riskWeight, int expectedRwa)
    {
        var service = BuildService(out _);
        var weight = decimal.Parse(riskWeight, System.Globalization.CultureInfo.InvariantCulture);
        var capital = await service.CalculateCapitalAsync(
            "client-1", 10_000_000m, weight, TestContext.Current.CancellationToken);
        Assert.Equal(expectedRwa, capital.RiskWeightedAssets);
    }

    [Fact]
    public async Task BreachLifecycle_Add_Query_Acknowledge_FiltersUnacknowledged()
    {
        var service = BuildService(out var breaches);

        var breach = new RiskBreach(
            // cspell:ignore EURUSD
            "breach-1", "order-1", "client-1", "EURUSD",
            RiskCheckType.CreditLimit, RiskSeverity.Critical,
            "Credit limit exceeded", 100_000m, 150_000m, DateTimeOffset.UtcNow);
        breaches.Add(breach);

        // By client and by severity.
        Assert.Single(await service.GetRiskBreachesByClientAsync(
            "client-1", TestContext.Current.CancellationToken));
        Assert.Equal(RiskSeverity.Critical, (await service.GetRiskBreachesBySeverityAsync(
            RiskSeverity.Critical, TestContext.Current.CancellationToken)).Single().Severity);
        Assert.Empty(await service.GetRiskBreachesBySeverityAsync(
            RiskSeverity.Warning, TestContext.Current.CancellationToken));

        // Unacknowledged until acknowledged.
        Assert.Single(await service.GetUnacknowledgedRiskBreachesAsync(
            TestContext.Current.CancellationToken));
        Assert.True(await service.AcknowledgeRiskBreachAsync(
            "breach-1", TestContext.Current.CancellationToken));
        Assert.Empty(await service.GetUnacknowledgedRiskBreachesAsync(
            TestContext.Current.CancellationToken));

        // Acknowledging an unknown id is a no-op.
        Assert.False(await service.AcknowledgeRiskBreachAsync(
            "no-such-breach", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SetRiskLimit_NewThenUpdate_IsUpdatedNotDuplicated()
    {
        var service = BuildService(out _);
        var limitId = "limit-1";

        var created = await service.SetRiskLimitAsync(new RiskLimit(
            limitId, "client-1", null, RiskLimitType.MaxOrderSize, 5_000_000m, true, DateTimeOffset.UtcNow),
            TestContext.Current.CancellationToken);
        Assert.Equal(5_000_000m, created.LimitValue);

        var updated = await service.SetRiskLimitAsync(
            created with { LimitValue = 7_000_000m }, TestContext.Current.CancellationToken);
        Assert.Equal(7_000_000m, updated.LimitValue);

        var active = await service.GetActiveRiskLimitsAsync(
            "client-1", null, TestContext.Current.CancellationToken);
        var list = active.ToList();
        Assert.Single(list);
        Assert.Equal(7_000_000m, list[0].LimitValue);
    }
}
