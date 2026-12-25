using BEX.Compliance.Application;
using BEX.Compliance.Domain;
using BEX.Integration.Tests.InMemory;

// cspell:ignore EURUSD GBPUSD watchlist

namespace BEX.Integration.Tests;

/// <summary>
/// Phase 7.1 tie-in: trade surveillance and compliance monitoring lifecycle,
/// driven through SurveillanceService against in-memory stores.
/// </summary>
public class ComplianceSurveillanceTests
{
    private static SurveillanceService BuildService(out InMemorySurveillanceRepository repo)
    {
        repo = new InMemorySurveillanceRepository();
        return new SurveillanceService(repo);
    }

    [Fact]
    public async Task AlertLifecycle_Record_Query_Acknowledge_FiltersUnacknowledged()
    {
        var service = BuildService(out var repo);

        var alert = await service.RecordAlertAsync(
            "order-101",
            "client-1",
            "EURUSD",
            "rule-watchlist-01",
            "WatchlistMatch",
            SurveillanceSeverity.Critical,
            "Client account match against insider-trading watch list",
            0m,
            1m,
            TestContext.Current.CancellationToken);

        // Verify alert created properly
        Assert.NotNull(alert.AlertId);
        Assert.Equal("client-1", alert.ClientId);
        Assert.Equal(SurveillanceSeverity.Critical, alert.Severity);
        Assert.False(alert.IsAcknowledged);

        // Query by client
        var clientAlerts = await service.GetAlertsByClientAsync("client-1", TestContext.Current.CancellationToken);
        Assert.Single(clientAlerts);

        // Query by severity
        var criticalAlerts = await service.GetAlertsBySeverityAsync(SurveillanceSeverity.Critical, TestContext.Current.CancellationToken);
        Assert.Single(criticalAlerts);

        var warningAlerts = await service.GetAlertsBySeverityAsync(SurveillanceSeverity.Warning, TestContext.Current.CancellationToken);
        Assert.Empty(warningAlerts);

        // Query by check type
        var watchlistAlerts = await service.GetAlertsByCheckTypeAsync("WatchlistMatch", TestContext.Current.CancellationToken);
        Assert.Single(watchlistAlerts);

        // Query unacknowledged
        var unacknowledgedAlerts = await service.GetUnacknowledgedAlertsAsync(TestContext.Current.CancellationToken);
        Assert.Single(unacknowledgedAlerts);

        // Acknowledge
        var ackResult = await service.AcknowledgeAlertAsync(alert.AlertId, TestContext.Current.CancellationToken);
        Assert.True(ackResult);

        // Verify unacknowledged list is now empty
        unacknowledgedAlerts = await service.GetUnacknowledgedAlertsAsync(TestContext.Current.CancellationToken);
        Assert.Empty(unacknowledgedAlerts);

        // Acknowledging non-existent alert returns false
        var badAck = await service.AcknowledgeAlertAsync("non-existent-alert-id", TestContext.Current.CancellationToken);
        Assert.False(badAck);
    }

    [Fact]
    public async Task MultipleAlerts_FilterByCheckType_ReturnsOnlyMatchingAlerts()
    {
        var service = BuildService(out _);

        await service.RecordAlertAsync(
            "order-1", "client-1", "EURUSD", "rule-1", "VolumeSpike",
            SurveillanceSeverity.Warning, "Excessive order volume", 1_000_000m, 5_000_000m,
            TestContext.Current.CancellationToken);

        await service.RecordAlertAsync(
            "order-2", "client-2", "GBPUSD", "rule-2", "ProhibitedInstrument",
            SurveillanceSeverity.Critical, "Instrument restricted for client profile", 0m, 1m,
            TestContext.Current.CancellationToken);

        var volumeAlerts = await service.GetAlertsByCheckTypeAsync("VolumeSpike", TestContext.Current.CancellationToken);
        Assert.Single(volumeAlerts);
        Assert.Equal("client-1", volumeAlerts.First().ClientId);

        var prohibitedAlerts = await service.GetAlertsByCheckTypeAsync("ProhibitedInstrument", TestContext.Current.CancellationToken);
        Assert.Single(prohibitedAlerts);
        Assert.Equal("client-2", prohibitedAlerts.First().ClientId);
    }
}
