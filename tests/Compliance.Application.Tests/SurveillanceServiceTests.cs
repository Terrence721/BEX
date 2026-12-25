using BEX.Compliance.Application;
using BEX.Compliance.Domain;

namespace BEX.Compliance.Application.Tests;

public sealed class SurveillanceServiceTests
{
    [Fact]
    public async Task RecordAlert_ValidInput_CreatesAndStoresAlert()
    {
        // Arrange
        var repo = new global::BEX.Compliance.Infrastructure.InMemorySurveillanceRepository();
        var service = new SurveillanceService(repo);

        // Act
        var alert = await service.RecordAlertAsync(
            "ORD-001", "CLIENT-001", "INSTR-001", "RULE-001",
            "PositionLimit", SurveillanceSeverity.Critical,
            "Position exceeds limit", 1000000m, 1200000m,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(alert);
        Assert.Equal("ORD-001", alert.OrderId);
        Assert.Equal("CLIENT-001", alert.ClientId);
        Assert.Equal("INSTR-001", alert.InstrumentId);
        Assert.Equal("RULE-001", alert.RuleId);
        Assert.Equal(SurveillanceSeverity.Critical, alert.Severity);
        Assert.Equal("Position exceeds limit", alert.Reason);
        Assert.Equal(1000000m, alert.LimitValue);
        Assert.Equal(1200000m, alert.ActualValue);
        Assert.False(alert.IsAcknowledged);
        Assert.NotEqual(default, alert.AlertId);
        Assert.True(alert.DetectedAt > DateTimeOffset.UtcNow.AddMinutes(-1));

        var stored = repo.GetByClientId("CLIENT-001").FirstOrDefault();
        Assert.NotNull(stored);
        Assert.Equal("ORD-001", stored.OrderId);
    }

    [Fact]
    public async Task RecordAlert_SecondCall_SucceedsWithUniqueId()
    {
        // Arrange
        var repo = new global::BEX.Compliance.Infrastructure.InMemorySurveillanceRepository();
        var service = new SurveillanceService(repo);

        // Act - First call generates a unique Guid AlertId
        var alert1 = await service.RecordAlertAsync(
            "ORD-002", "CLIENT-002", "INSTR-002", "RULE-002",
            "PositionLimit", SurveillanceSeverity.Critical,
            "Position exceeds limit", 1000000m, 1100000m,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act - Second call also generates a unique (different) AlertId, should succeed
        var alert2 = await service.RecordAlertAsync(
            "ORD-002", "CLIENT-003", "INSTR-003", "RULE-003",
            "PositionLimit", SurveillanceSeverity.Critical,
            "Different position", 500000m, 600000m,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert - Both should succeed since AlertIds are auto-generated and unique
        Assert.NotNull(alert1);
        Assert.NotNull(alert2);
        Assert.NotEqual(alert1.AlertId, alert2.AlertId);
    }

    [Fact]
    public async Task GetAlertsByClient_ReturnsAlertsForClient()
    {
        // Arrange
        var repo = new global::BEX.Compliance.Infrastructure.InMemorySurveillanceRepository();
        var service = new SurveillanceService(repo);

        await service.RecordAlertAsync(
            "ORD-001", "CLIENT-A", "INSTR-001", "RULE-001",
            "PositionLimit", SurveillanceSeverity.Critical,
            "Position exceeds limit", 1000000m, 1200000m,
            cancellationToken: TestContext.Current.CancellationToken);
        await service.RecordAlertAsync(
            "ORD-002", "CLIENT-A", "INSTR-002", "RULE-002",
            "RiskLimit", SurveillanceSeverity.Warning,
            "Risk limit breached", 500000m, 550000m,
            cancellationToken: TestContext.Current.CancellationToken);
        await service.RecordAlertAsync(
            "ORD-003", "CLIENT-B", "INSTR-003", "RULE-003",
            "MarginLimit", SurveillanceSeverity.Critical,
            "Margin close to limit", 200000m, 190000m,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act - materialize to avoid deferred enumeration pitfalls
        var alerts = (await service.GetAlertsByClientAsync("CLIENT-A", TestContext.Current.CancellationToken)).ToList();

        // Assert
        Assert.Equal(2, alerts.Count);
        Assert.All(alerts, a => Assert.Equal("CLIENT-A", a.ClientId));
    }

    [Fact]
    public async Task GetAlertsByClient_NonExistentClient_ReturnsEmpty()
    {
        // Arrange
        var repo = new global::BEX.Compliance.Infrastructure.InMemorySurveillanceRepository();
        var service = new SurveillanceService(repo);

        // Act - materialize to avoid deferred enumeration pitfalls
        var alerts = (await service.GetAlertsByClientAsync("NONEXISTENT", TestContext.Current.CancellationToken)).ToList();

        // Assert
        Assert.Empty(alerts);
    }

    [Fact]
    public async Task GetAlertsBySeverity_ReturnsAlertsMatchingSeverity()
    {
        // Arrange
        var repo = new global::BEX.Compliance.Infrastructure.InMemorySurveillanceRepository();
        var service = new SurveillanceService(repo);

        await service.RecordAlertAsync(
            "ORD-001", "CLIENT-A", "INSTR-001", "RULE-001",
            "PositionLimit", SurveillanceSeverity.Critical,
            "Position exceeds limit", 1000000m, 1200000m,
            cancellationToken: TestContext.Current.CancellationToken);
        await service.RecordAlertAsync(
            "ORD-002", "CLIENT-A", "INSTR-002", "RULE-002",
            "RiskLimit", SurveillanceSeverity.Warning,
            "Risk limit breached", 500000m, 550000m,
            cancellationToken: TestContext.Current.CancellationToken);
        await service.RecordAlertAsync(
            "ORD-003", "CLIENT-B", "INSTR-003", "RULE-003",
            "MarginLimit", SurveillanceSeverity.Critical,
            "Margin close to limit", 200000m, 190000m,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act - materialize to avoid deferred enumeration pitfalls
        var criticalAlerts = (await service.GetAlertsBySeverityAsync(SurveillanceSeverity.Critical, TestContext.Current.CancellationToken)).ToList();
        var warningAlerts = (await service.GetAlertsBySeverityAsync(SurveillanceSeverity.Warning, TestContext.Current.CancellationToken)).ToList();

        // Assert
        Assert.Equal(2, criticalAlerts.Count);
        Assert.Equal(SurveillanceSeverity.Critical, criticalAlerts[0].Severity);
        Assert.Single(warningAlerts);
        Assert.Equal(SurveillanceSeverity.Warning, warningAlerts[0].Severity);
    }

    [Fact]
    public async Task GetAlertsByCheckType_ReturnsAlertsMatchingCheckType()
    {
        // Arrange
        var repo = new global::BEX.Compliance.Infrastructure.InMemorySurveillanceRepository();
        var service = new SurveillanceService(repo);

        await service.RecordAlertAsync(
            "ORD-001", "CLIENT-A", "INSTR-001", "RULE-001",
            "PositionLimit", SurveillanceSeverity.Critical,
            "Position exceeds limit", 1000000m, 1200000m,
            cancellationToken: TestContext.Current.CancellationToken);
        await service.RecordAlertAsync(
            "ORD-002", "CLIENT-A", "INSTR-002", "RULE-002",
            "RiskLimit", SurveillanceSeverity.Warning,
            "Risk limit breached", 500000m, 550000m,
            cancellationToken: TestContext.Current.CancellationToken);
        await service.RecordAlertAsync(
            "ORD-003", "CLIENT-B", "INSTR-003", "RULE-003",
            "MarginLimit", SurveillanceSeverity.Critical,
            "Margin close to limit", 200000m, 190000m,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act - materialize to avoid deferred enumeration pitfalls
        var positionAlerts = (await service.GetAlertsByCheckTypeAsync("PositionLimit", TestContext.Current.CancellationToken)).ToList();
        var riskAlerts = (await service.GetAlertsByCheckTypeAsync("RiskLimit", TestContext.Current.CancellationToken)).ToList();

        // Assert
        Assert.Single(positionAlerts);
        Assert.Equal("PositionLimit", positionAlerts[0].CheckType);
        Assert.Single(riskAlerts);
        Assert.Equal("RiskLimit", riskAlerts[0].CheckType);
    }

    [Fact]
    public async Task GetUnacknowledgedAlerts_ReturnsOnlyUnacknowledged()
    {
        // Arrange
        var repo = new global::BEX.Compliance.Infrastructure.InMemorySurveillanceRepository();
        var service = new SurveillanceService(repo);

        await service.RecordAlertAsync(
            "ORD-001", "CLIENT-A", "INSTR-001", "RULE-001",
            "PositionLimit", SurveillanceSeverity.Critical,
            "Position exceeds limit", 1000000m, 1200000m,
            cancellationToken: TestContext.Current.CancellationToken);
        await service.RecordAlertAsync(
            "ORD-002", "CLIENT-A", "INSTR-002", "RULE-002",
            "RiskLimit", SurveillanceSeverity.Warning,
            "Risk limit breached", 500000m, 550000m,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act - materialize to avoid deferred enumeration pitfalls
        var unacknowledged = (await service.GetUnacknowledgedAlertsAsync(TestContext.Current.CancellationToken)).ToList();

        // Assert
        Assert.Equal(2, unacknowledged.Count);
        Assert.All(unacknowledged, a => Assert.False(a.IsAcknowledged));
    }

    [Fact]
    public async Task AcknowledgeAlert_ExistingAlert_ReturnsTrue()
    {
        // Arrange
        var repo = new global::BEX.Compliance.Infrastructure.InMemorySurveillanceRepository();
        var service = new SurveillanceService(repo);

        var alert = await service.RecordAlertAsync(
            "ORD-001", "CLIENT-A", "INSTR-001", "RULE-001",
            "PositionLimit", SurveillanceSeverity.Critical,
            "Position exceeds limit", 1000000m, 1200000m,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var result = await service.AcknowledgeAlertAsync(alert.AlertId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result);

        var stored = repo.GetByClientId("CLIENT-A").FirstOrDefault(a => a.AlertId == alert.AlertId);
        Assert.True(stored!.IsAcknowledged);
    }

    [Fact]
    public async Task AcknowledgeAlert_NonExistentAlert_ReturnsFalse()
    {
        // Arrange
        var repo = new global::BEX.Compliance.Infrastructure.InMemorySurveillanceRepository();
        var service = new SurveillanceService(repo);

        // Act
        var result = await service.AcknowledgeAlertAsync("NONEXISTENT-ID", TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task ServiceRepositoryIntegration_CompleteLifecycle()
    {
        // Arrange
        var repo = new global::BEX.Compliance.Infrastructure.InMemorySurveillanceRepository();
        var service = new SurveillanceService(repo);

        // Act - Record alerts
        var alert1 = await service.RecordAlertAsync(
            "ORD-001", "CLIENT-A", "INSTR-001", "RULE-001",
            "PositionLimit", SurveillanceSeverity.Critical,
            "Position exceeds limit", 1000000m, 1200000m,
            TestContext.Current.CancellationToken);
        var alert2 = await service.RecordAlertAsync(
            "ORD-002", "CLIENT-B", "INSTR-002", "RULE-002",
            "RiskLimit", SurveillanceSeverity.Warning,
            "Risk limit breached", 500000m, 550000m,
            TestContext.Current.CancellationToken);

        // Get alerts by client - materialize to avoid deferred enumeration pitfalls
        var clientAAlerts = (await service.GetAlertsByClientAsync("CLIENT-A", TestContext.Current.CancellationToken)).ToList();
        var clientBAlerts = (await service.GetAlertsByClientAsync("CLIENT-B", TestContext.Current.CancellationToken)).ToList();

        // Get unacknowledged - materialize to avoid deferred enumeration pitfalls
        var unacknowledged = (await service.GetUnacknowledgedAlertsAsync(TestContext.Current.CancellationToken)).ToList();

        // Acknowledge one
        var acknowledged = await service.AcknowledgeAlertAsync(alert1.AlertId, TestContext.Current.CancellationToken);

        // Get by severity - materialize to avoid deferred enumeration pitfalls
        var criticalAlerts = (await service.GetAlertsBySeverityAsync(SurveillanceSeverity.Critical, TestContext.Current.CancellationToken)).ToList();

        // Assert
        Assert.Single(clientAAlerts);
        Assert.Equal("CLIENT-A", clientAAlerts[0].ClientId);
        Assert.Single(clientBAlerts);
        Assert.Equal("CLIENT-B", clientBAlerts[0].ClientId);
        Assert.Equal(2, unacknowledged.Count);
        Assert.True(acknowledged);
        Assert.Single(criticalAlerts);
        Assert.Equal(SurveillanceSeverity.Critical, criticalAlerts[0].Severity);

        // Use the actual Guid AlertId values from the service returns
        Assert.Equal(alert1.AlertId, clientAAlerts[0].AlertId);
        Assert.Equal(alert2.AlertId, clientBAlerts[0].AlertId);
    }

    // ---- cross-context settlement hold obligation: alert event publishing ----

    [Fact]
    public async Task RecordAlert_Critical_PublishesUnacknowledgedAlertEvent()
    {
        // Arrange
        var repo = new global::BEX.Compliance.Infrastructure.InMemorySurveillanceRepository();
        var publisher = new global::BEX.Compliance.Infrastructure.Publishers.InMemoryComplianceAlertPublisher();
        var service = new SurveillanceService(repo, publisher);

        // Act
        var alert = await service.RecordAlertAsync(
            "ORD-001", "CLIENT-001", "INSTR-001", "RULE-001",
            "PositionLimit", SurveillanceSeverity.Critical,
            "Position exceeds limit", 1000000m, 1200000m,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var published = Assert.Single(publisher.Published);
        Assert.Equal(alert.AlertId, published.AlertId);
        Assert.Equal("CLIENT-001", published.ClientId);
        Assert.Equal("Critical", published.Severity);
        Assert.False(published.Acknowledged);
    }

    [Fact]
    public async Task RecordAlert_Warning_DoesNotPublish()
    {
        // Arrange
        var repo = new global::BEX.Compliance.Infrastructure.InMemorySurveillanceRepository();
        var publisher = new global::BEX.Compliance.Infrastructure.Publishers.InMemoryComplianceAlertPublisher();
        var service = new SurveillanceService(repo, publisher);

        // Act
        await service.RecordAlertAsync(
            "ORD-001", "CLIENT-001", "INSTR-001", "RULE-001",
            "VolumeSpike", SurveillanceSeverity.Warning,
            "Excessive volume", 1000000m, 1500000m,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert - only Critical alerts raise settlement holds
        Assert.Empty(publisher.Published);
    }

    [Fact]
    public async Task AcknowledgeAlert_Critical_PublishesReleaseEvent()
    {
        // Arrange
        var repo = new global::BEX.Compliance.Infrastructure.InMemorySurveillanceRepository();
        var publisher = new global::BEX.Compliance.Infrastructure.Publishers.InMemoryComplianceAlertPublisher();
        var service = new SurveillanceService(repo, publisher);

        var alert = await service.RecordAlertAsync(
            "ORD-001", "CLIENT-001", "INSTR-001", "RULE-001",
            "PositionLimit", SurveillanceSeverity.Critical,
            "Position exceeds limit", 1000000m, 1200000m,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        Assert.True(await service.AcknowledgeAlertAsync(alert.AlertId, TestContext.Current.CancellationToken));

        // Assert - two events: the hold, then the release for the same alert
        var events = publisher.Published;
        Assert.Equal(2, events.Count);
        Assert.False(events[0].Acknowledged);
        Assert.True(events[1].Acknowledged);
        Assert.Equal(alert.AlertId, events[1].AlertId);
        Assert.Equal("CLIENT-001", events[1].ClientId);
    }

    [Fact]
    public async Task NoPublisher_RecordingStillSucceeds()
    {
        // Arrange - one-arg constructor (no publisher) preserves source compatibility
        var repo = new global::BEX.Compliance.Infrastructure.InMemorySurveillanceRepository();
        var service = new SurveillanceService(repo);

        // Act / Assert
        var alert = await service.RecordAlertAsync(
            "ORD-001", "CLIENT-001", "INSTR-001", "RULE-001",
            "PositionLimit", SurveillanceSeverity.Critical,
            "Position exceeds limit", 1000000m, 1200000m,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(alert.IsAcknowledged);
    }
}

