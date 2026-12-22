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
}
