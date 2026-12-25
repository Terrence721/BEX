// cspell:ignore EURUSD GBPUSD

namespace BEX.Risk.Domain.Tests;

public sealed class RiskTests
{
    [Fact]
    public void CreateRiskCheck_DefaultValues()
    {
        var check = new RiskCheck(
            "CHK-001",
            "ORD-001",
            "CLIENT-001",
            "EURUSD",
            RiskCheckType.CreditLimit,
            RiskStatus.Pass,
            null,
            default);

        Assert.Equal("CHK-001", check.CheckId);
        Assert.Equal("ORD-001", check.OrderId);
        Assert.Equal("CLIENT-001", check.ClientId);
        Assert.Equal("EURUSD", check.InstrumentId);
        Assert.Equal(RiskCheckType.CreditLimit, check.CheckType);
        Assert.Equal(RiskStatus.Pass, check.Status);
        Assert.Null(check.BreachReason);
        Assert.Equal(DateTimeOffset.UtcNow.Date, check.CheckedAt.Date);
    }

    [Fact]
    public void CreateRiskCheck_WithBreachReason()
    {
        var check = new RiskCheck(
            "CHK-002",
            "ORD-002",
            "CLIENT-002",
            "GBPUSD",
            RiskCheckType.MaxOrderSize,
            RiskStatus.Fail,
            "Order size 500000 exceeds max order size 100000 for client CLIENT-002",
            DateTimeOffset.UtcNow);

        Assert.Equal(RiskCheckType.MaxOrderSize, check.CheckType);
        Assert.Equal(RiskStatus.Fail, check.Status);
        Assert.Equal("Order size 500000 exceeds max order size 100000 for client CLIENT-002", check.BreachReason);
    }

    [Fact]
    public void CreateRiskLimit_DefaultValues()
    {
        var limit = new RiskLimit(
            "LIM-001",
            "CLIENT-001",
            null,
            RiskLimitType.CreditLimit,
            1000000m,
            true,
            default);

        Assert.Equal("LIM-001", limit.LimitId);
        Assert.Equal("CLIENT-001", limit.ClientId);
        Assert.Null(limit.InstrumentId);
        Assert.Equal(RiskLimitType.CreditLimit, limit.LimitType);
        Assert.Equal(1000000m, limit.LimitValue);
        Assert.True(limit.IsActive);
        Assert.Equal(DateTimeOffset.UtcNow.Date, limit.CreatedAt.Date);
    }

    [Fact]
    public void RiskLimit_Immutability()
    {
        var original = new RiskLimit(
            "LIM-001",
            "CLIENT-001",
            "EURUSD",
            RiskLimitType.MaxOrderSize,
            500000m,
            true,
            DateTimeOffset.UtcNow);

        var modified = original with { LimitValue = 750000m };

        Assert.Equal(500000m, original.LimitValue);
        Assert.Equal(750000m, modified.LimitValue);
        Assert.NotSame(original, modified);
    }

    [Fact]
    public void CreateBaselIIICapital_DefaultValues()
    {
        var capital = new BaselIIICapital("CLIENT-001", 1000000m, BaselIIIRiskWeights.Corporate, default);

        Assert.Equal("CLIENT-001", capital.ClientId);
        Assert.Equal(1000000m, capital.ExposureAtDefault);
        Assert.Equal(1m, capital.RiskWeight);
        Assert.Equal(DateTimeOffset.UtcNow.Date, capital.CalculatedAt.Date);
    }

    [Fact]
    public void BaselIIICapital_RiskWeightedAssetsAndRequiredCapital()
    {
        var capital = new BaselIIICapital("CLIENT-001", 1000000m, 0.50m, DateTimeOffset.UtcNow);

        Assert.Equal(500000m, capital.RiskWeightedAssets);
        Assert.Equal(40000m, capital.RequiredCapital);
    }

    [Fact]
    public void BaselIIICapital_MinimumCapitalRatioIsEightPercent()
    {
        Assert.Equal(0.08m, BaselIIICapital.MinimumCapitalRatio);
    }

    [Fact]
    public void BaselIIIRiskWeights_IncludesAllExpectedBands()
    {
        Assert.Equal(0m, BaselIIIRiskWeights.Sovereign);
        Assert.Equal(0.20m, BaselIIIRiskWeights.PublicSector);
        Assert.Equal(0.50m, BaselIIIRiskWeights.Bank);
        Assert.Equal(1m, BaselIIIRiskWeights.Corporate);
        Assert.Equal(0.75m, BaselIIIRiskWeights.Retail);
    }

    [Fact]
    public void CreateRiskBreach_DefaultValues()
    {
        var breach = new RiskBreach(
            "BR-001",
            "ORD-001",
            "CLIENT-001",
            "EURUSD",
            RiskCheckType.MaxOrderSize,
            RiskSeverity.Critical,
            "Order size 500000 exceeds max order size 100000",
            100000m,
            500000m,
            default);

        Assert.Equal("BR-001", breach.BreachId);
        Assert.Equal("ORD-001", breach.OrderId);
        Assert.Equal("CLIENT-001", breach.ClientId);
        Assert.Equal("EURUSD", breach.InstrumentId);
        Assert.Equal(RiskCheckType.MaxOrderSize, breach.CheckType);
        Assert.Equal(RiskSeverity.Critical, breach.Severity);
        Assert.Equal("Order size 500000 exceeds max order size 100000", breach.Reason);
        Assert.Equal(100000m, breach.LimitValue);
        Assert.Equal(500000m, breach.ActualValue);
        Assert.Equal(DateTimeOffset.UtcNow.Date, breach.BreachedAt.Date);
        Assert.False(breach.IsAcknowledged);
    }

    [Fact]
    public void RiskBreach_Immutability()
    {
        var original = new RiskBreach(
            "BR-001",
            "ORD-001",
            "CLIENT-001",
            "EURUSD",
            RiskCheckType.PositionLimit,
            RiskSeverity.Warning,
            "Position approaching limit",
            500000m,
            450000m,
            DateTimeOffset.UtcNow);

        var acknowledged = original with { IsAcknowledged = true };

        Assert.False(original.IsAcknowledged);
        Assert.True(acknowledged.IsAcknowledged);
        Assert.NotSame(original, acknowledged);
    }
}
