// cspell:ignore EURUSD watchlist checktype

extern alias ComplianceApiProgram;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BEX.Compliance.Domain;
using BEX.Settlement.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace BEX.Integration.Tests;

/// <summary>
/// End-to-end integration tests for the Compliance API endpoints (Phase 7.1
/// surveillance alert lifecycle: record → query → acknowledge).
/// Spins up the actual Minimal API host and tests HTTP request/response
/// round-trips. No Cloud SQL dependency — the surveillance repository is
/// replaced with the in-memory store registered as a singleton so data
/// persists across requests.
/// </summary>
public class ComplianceApiEndpointTests : IClassFixture<ComplianceApiWebApplicationFactory>
{
    private readonly ComplianceApiWebApplicationFactory _factory;
    private readonly HttpClient _client;

    // ASP.NET serializes enums as strings ("Warning"/"Critical") and JSON in
    // camelCase (alertId, orderId, etc.), so client-side deserialization must
    // be case-insensitive and understand string enums.
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public ComplianceApiEndpointTests(ComplianceApiWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<SurveillanceAlert> RecordAlertAsync(
        string orderId,
        string clientId,
        string checkType,
        SurveillanceSeverity severity,
        string reason)
    {
        var dto = new
        {
            OrderId = orderId,
            ClientId = clientId,
            InstrumentId = "EURUSD",
            RuleId = $"rule-{checkType.ToLowerInvariant()}",
            CheckType = checkType,
            Severity = severity.ToString(),
            Reason = reason,
            LimitValue = 1_000_000m,
            ActualValue = 1_500_000m
        };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync("/api/compliance/alerts", content, TestContext.Current.CancellationToken);
        var alert = await response.Content.ReadFromJsonAsync<SurveillanceAlert>(_jsonOptions, TestContext.Current.CancellationToken);
        return alert!;
    }

    [Fact]
    public async Task RecordAlertEndpoint_ReturnsCreatedAlert()
    {
        // Act
        var before = DateTimeOffset.UtcNow;
        var response = await _client.PostAsync(
            "/api/compliance/alerts",
            new StringContent(JsonSerializer.Serialize(new
            {
                OrderId = "comp-order-1",
                ClientId = "comp-client-1",
                InstrumentId = "EURUSD",
                RuleId = "rule-watchlist-01",
                CheckType = "WatchlistMatch",
                Severity = "Critical",
                Reason = "Client account match against insider-trading watch list",
                LimitValue = 0m,
                ActualValue = 1m
            }), Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var alert = await response.Content.ReadFromJsonAsync<SurveillanceAlert>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(alert);
        Assert.Equal("comp-order-1", alert.OrderId);
        Assert.Equal("comp-client-1", alert.ClientId);
        Assert.Equal(SurveillanceSeverity.Critical, alert.Severity);
        Assert.False(alert.IsAcknowledged);
        Assert.NotEqual(default, alert.AlertId);
        Assert.InRange(alert.DetectedAt, before, DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task GetAlertsByClientEndpoint_ReturnsOnlyMatchingClient()
    {
        // Arrange - two alerts for one client, one for another
        await RecordAlertAsync("comp-order-2", "comp-client-2", "WatchlistMatch", SurveillanceSeverity.Critical, "watch list match");
        await RecordAlertAsync("comp-order-3", "comp-client-2", "VolumeSpike", SurveillanceSeverity.Warning, "excessive volume");
        await RecordAlertAsync("comp-order-4", "comp-client-3", "WatchlistMatch", SurveillanceSeverity.Critical, "other client");

        // Act
        var response = await _client.GetAsync("/api/compliance/alerts/client/comp-client-2", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var alerts = await response.Content.ReadFromJsonAsync<List<SurveillanceAlert>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(alerts);
        Assert.Contains(alerts, a => a.OrderId == "comp-order-2");
        Assert.Contains(alerts, a => a.OrderId == "comp-order-3");
        Assert.All(alerts, a => Assert.Equal("comp-client-2", a.ClientId));
    }

    [Fact]
    public async Task GetAlertsBySeverityEndpoint_ReturnsMatchingSeverity()
    {
        // Arrange
        await RecordAlertAsync("comp-order-5", "comp-client-4", "PositionLimit", SurveillanceSeverity.Critical, "position exceeds limit");
        await RecordAlertAsync("comp-order-6", "comp-client-4", "RiskLimit", SurveillanceSeverity.Warning, "risk limit breached");

        // Act
        var response = await _client.GetAsync("/api/compliance/alerts/severity/Critical", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var alerts = await response.Content.ReadFromJsonAsync<List<SurveillanceAlert>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(alerts);
        Assert.Contains(alerts, a => a.OrderId == "comp-order-5");
        Assert.All(alerts, a => Assert.Equal(SurveillanceSeverity.Critical, a.Severity));
    }

    [Fact]
    public async Task GetAlertsByCheckTypeEndpoint_ReturnsMatchingCheckType()
    {
        // Arrange
        await RecordAlertAsync("comp-order-7", "comp-client-5", "WatchlistMatch", SurveillanceSeverity.Critical, "watch list match");
        await RecordAlertAsync("comp-order-8", "comp-client-5", "VolumeSpike", SurveillanceSeverity.Warning, "excessive volume");

        // Act
        var response = await _client.GetAsync("/api/compliance/alerts/checktype/VolumeSpike", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var alerts = await response.Content.ReadFromJsonAsync<List<SurveillanceAlert>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(alerts);
        Assert.Contains(alerts, a => a.OrderId == "comp-order-8");
        Assert.All(alerts, a => Assert.Equal("VolumeSpike", a.CheckType));
    }

    [Fact]
    public async Task AlertLifecycle_Acknowledge_MovesAlertOutOfUnacknowledged()
    {
        // Arrange - two alerts for a client unique to this test
        var first = await RecordAlertAsync("comp-order-9", "comp-client-6", "WatchlistMatch", SurveillanceSeverity.Critical, "first");
        var second = await RecordAlertAsync("comp-order-10", "comp-client-6", "WatchlistMatch", SurveillanceSeverity.Critical, "second");

        // Act
        var response = await _client.PostAsync(
            $"/api/compliance/alerts/{first.AlertId}/acknowledge",
            new StringContent(string.Empty, Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        // Assert - 204, and the alert now shows acknowledged via the client query
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var byClientResponse = await _client.GetAsync("/api/compliance/alerts/client/comp-client-6", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, byClientResponse.StatusCode);
        var byClient = (await byClientResponse.Content.ReadFromJsonAsync<List<SurveillanceAlert>>(_jsonOptions, TestContext.Current.CancellationToken))!;
        var acknowledgedAlert = byClient.Single(a => a.AlertId == first.AlertId);
        Assert.True(acknowledgedAlert.IsAcknowledged);
        Assert.Contains(byClient, a => a.AlertId == second.AlertId && !a.IsAcknowledged);

        // The global unacknowledged feed excludes the acknowledged alert but keeps the other
        var unacknowledgedResponse = await _client.GetAsync("/api/compliance/alerts/unacknowledged", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, unacknowledgedResponse.StatusCode);
        var unacknowledged = (await unacknowledgedResponse.Content.ReadFromJsonAsync<List<SurveillanceAlert>>(_jsonOptions, TestContext.Current.CancellationToken))!;
        Assert.Contains(unacknowledged, a => a.AlertId == second.AlertId);
        Assert.DoesNotContain(unacknowledged, a => a.AlertId == first.AlertId);
    }

    [Fact]
    public async Task AcknowledgeAlertEndpoint_UnknownAlert_ReturnsNotFound()
    {
        // Act
        var response = await _client.PostAsync(
            "/api/compliance/alerts/nonexistent-alert-id/acknowledge",
            new StringContent(string.Empty, Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

/// <summary>
/// Custom WebApplicationFactory that spins up the Compliance Minimal API host
/// using the same Program.cs entry point. The surveillance repository is
/// replaced with the in-memory store registered as a singleton so data
/// persists across POST→GET requests within a test.
/// </summary>
public class ComplianceApiWebApplicationFactory : WebApplicationFactory<ComplianceApiProgram::Program>
{
    // The hold gate can be injected so a cross-context interaction test shares one
    // gate instance between the Compliance and Settlement hosts; without one a
    // private gate is used, leaving the existing endpoint tests unaffected.
    // xUnit resolves the class fixture via the parameterless constructor, so the
    // injectable form is a separate internal constructor.
    private readonly InMemorySettlementHoldGate _holdGate;

    public ComplianceApiWebApplicationFactory() : this(new InMemorySettlementHoldGate())
    {
    }

    internal ComplianceApiWebApplicationFactory(InMemorySettlementHoldGate holdGate)
    {
        _holdGate = holdGate;
    }

    /// <summary>
    /// Settlement hold gate for the cross-context obligation. The bridge below
    /// marks a client held when a Critical alert is recorded and releases it on
    /// acknowledgment; the Settlement API host in the interaction tests uses the
    /// same gate instance so it observes the same held state.
    /// </summary>
    public InMemorySettlementHoldGate InMemoryHoldGate => _holdGate;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            // Singleton so the in-memory data persists across the multiple
            // HTTP requests within one test (POST → GET).
            services.AddSingleton<ISurveillanceRepository>(new BEX.Compliance.Infrastructure.InMemorySurveillanceRepository());

            // Wire the cross-context bridge: Compliance publishes Critical-alert
            // events, and this publisher feeds them into the shared settlement
            // hold gate, exactly as a production event backbone would.
            services.AddSingleton<ISurveillanceAlertPublisher>(
                new BEX.Integration.Tests.InMemory.ComplianceAlertSettlementBridge(_holdGate));
        });
    }
}
