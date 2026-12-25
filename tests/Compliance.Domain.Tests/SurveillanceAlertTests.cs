namespace BEX.Compliance.Domain.Tests;

public sealed class SurveillanceAlertTests
{
    [Fact]
    public void CreateAlert_DefaultValues()
    {
        var alert = new SurveillanceAlert(
            "ALT-001",
            "ORD-001",
            "CLIENT-001",
            "EURUSD",
            "rule-watchlist-01",
            "WatchlistMatch",
            SurveillanceSeverity.Critical,
            "Client account match against insider-trading watch list",
            0m,
            1m,
            DateTimeOffset.UtcNow);

        Assert.Equal("ALT-001", alert.AlertId);
        Assert.Equal("ORD-001", alert.OrderId);
        Assert.Equal("CLIENT-001", alert.ClientId);
        Assert.Equal("EURUSD", alert.InstrumentId);
        Assert.Equal("rule-watchlist-01", alert.RuleId);
        Assert.Equal("WatchlistMatch", alert.CheckType);
        Assert.Equal(SurveillanceSeverity.Critical, alert.Severity);
        Assert.Equal(0m, alert.LimitValue);
        Assert.Equal(1m, alert.ActualValue);
        Assert.False(alert.IsAcknowledged);
        Assert.Equal(alert.DetectedAtUtc, alert.DetectedAt);
    }

    [Fact]
    public void CreateAlert_DefaultDetectedAt_WhenNotSupplied()
    {
        var before = DateTimeOffset.UtcNow;
        var alert = new SurveillanceAlert(
            "ALT-002",
            "ORD-002",
            "CLIENT-002",
            "GBPUSD",
            "rule-volume-01",
            "VolumeSpike",
            SurveillanceSeverity.Warning,
            "Excessive order volume",
            1_000_000m,
            5_000_000m,
            default);
        var after = DateTimeOffset.UtcNow;

        Assert.InRange(alert.DetectedAt, before, after);
    }

    [Fact]
    public void CreateAlert_ExplicitDetectedAt_IsPreserved()
    {
        var detectedAt = new DateTimeOffset(2026, 1, 15, 12, 30, 0, TimeSpan.Zero);
        var alert = new SurveillanceAlert(
            "ALT-003",
            "ORD-003",
            "CLIENT-003",
            "USDJPY",
            "rule-instrument-01",
            "ProhibitedInstrument",
            SurveillanceSeverity.Critical,
            "Instrument restricted for client profile",
            0m,
            1m,
            detectedAt);

        Assert.Equal(detectedAt, alert.DetectedAt);
    }

    [Fact]
    public void Alert_Immutability()
    {
        var original = new SurveillanceAlert(
            "ALT-001",
            "ORD-001",
            "CLIENT-001",
            "EURUSD",
            "rule-watchlist-01",
            "WatchlistMatch",
            SurveillanceSeverity.Warning,
            "Initial reason",
            0m,
            1m,
            DateTimeOffset.UtcNow);

        var acknowledged = original with { IsAcknowledged = true };

        Assert.False(original.IsAcknowledged);
        Assert.True(acknowledged.IsAcknowledged);
        Assert.NotSame(original, acknowledged);
    }

    [Fact]
    public void Severity_ValuesAreDistinct()
    {
        Assert.NotEqual(SurveillanceSeverity.Warning, SurveillanceSeverity.Critical);
    }
}
