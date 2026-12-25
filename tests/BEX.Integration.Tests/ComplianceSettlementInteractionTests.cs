extern alias ComplianceApiProgram;
extern alias SettlementApiProgram;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BEX.Compliance.Domain;
using BEX.Settlement.Domain;
using BEX.Settlement.Infrastructure;

// cspell:ignore EURUSD Watchlist

namespace BEX.Integration.Tests;

/// <summary>
/// Cross-context integration tests for the settlement hold obligation: a client
/// with an unacknowledged Critical compliance surveillance alert is held at
/// settlement (confirm/settle/fail rejected), and the hold releases when the
/// alert is acknowledged.
///
/// The two bounded contexts never reference each other in production code —
/// Compliance publishes a Critical-alert wire event and Settlement consumes an
/// abstract hold-gate port. The test-side <c>ComplianceAlertSettlementBridge</c>
/// is where the two meet: one shared <c>InMemorySettlementHoldGate</c> instance
/// is handed to both the Compliance host (as the publisher's target) and the
/// Settlement host (as the service's gate), so a hold raised through the
/// Compliance HTTP surface is observed through the Settlement HTTP surface.
/// </summary>
public class ComplianceSettlementInteractionTests
{
    // ASP.NET serializes enums as strings and JSON in camelCase, so client-side
    // deserialization must be case-insensitive and understand string enums.
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task CriticalAlert_Records_HoldBlocksSettlement_Acknowledge_ThenReleases()
    {
        // Arrange - one gate shared by both hosts; the compliance bridge feeds it
        var sharedGate = new InMemorySettlementHoldGate();
        await using var compliance = new ComplianceApiWebApplicationFactory(sharedGate);
        await using var settlement = new SettlementApiWebApplicationFactory(sharedGate);

        var complianceClient = compliance.CreateClient();
        var settlementClient = settlement.CreateClient();

        // A pending settlement instruction for the client we will hold
        var instruction = await CreateSettlementAsync(settlementClient, "cross-client-1");

        // Act 1 - record a Critical alert for that client
        var alert = await RecordAlertAsync(
            complianceClient,
            "cross-order-1",
            "cross-client-1",
            "WatchlistMatch",
            SurveillanceSeverity.Critical,
            "watch list match");

        // Assert 1 - the gate is held and the settlement host blocks transitions
        // (confirm and fail are reachable from Pending; settle is not, and the
        // state machine rejects it with 404 before the hold check ever runs)
        Assert.True(sharedGate.IsHeld("cross-client-1"));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await PostAsync(settlementClient, $"/api/settlement/instructions/{instruction.SettlementId}/confirm")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await PostFailAsync(settlementClient, instruction.SettlementId, "attempt while held")).StatusCode);

        // Act 2 - acknowledge the alert
        var acknowledge = await complianceClient.PostAsync(
            $"/api/compliance/alerts/{alert.AlertId}/acknowledge",
            new StringContent(string.Empty, Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        // Assert 2 - the hold released and the settlement host now transitions normally
        Assert.Equal(HttpStatusCode.NoContent, acknowledge.StatusCode);
        Assert.False(sharedGate.IsHeld("cross-client-1"));
        Assert.Equal(HttpStatusCode.NoContent,
            (await PostAsync(settlementClient, $"/api/settlement/instructions/{instruction.SettlementId}/confirm")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await PostAsync(settlementClient, $"/api/settlement/instructions/{instruction.SettlementId}/settle")).StatusCode);

        var settled = await ReadInstructionAsync(settlementClient, instruction.SettlementId);
        Assert.Equal(SettlementStatus.Settled, settled.Status);
    }

    [Fact]
    public async Task WarningAlert_DoesNotHoldSettlement()
    {
        // Arrange
        var sharedGate = new InMemorySettlementHoldGate();
        await using var compliance = new ComplianceApiWebApplicationFactory(sharedGate);
        await using var settlement = new SettlementApiWebApplicationFactory(sharedGate);

        var complianceClient = compliance.CreateClient();
        var settlementClient = settlement.CreateClient();

        var instruction = await CreateSettlementAsync(settlementClient, "cross-client-2");

        // Act - record a Warning (non-Critical) alert
        await RecordAlertAsync(
            complianceClient,
            "cross-order-2",
            "cross-client-2",
            "VolumeSpike",
            SurveillanceSeverity.Warning,
            "excessive volume");

        // Assert - Warning never raises a hold, so settlement proceeds
        Assert.False(sharedGate.IsHeld("cross-client-2"));
        Assert.Equal(HttpStatusCode.NoContent,
            (await PostAsync(settlementClient, $"/api/settlement/instructions/{instruction.SettlementId}/confirm")).StatusCode);
    }

    [Fact]
    public async Task TwoCriticalAlerts_StayHeld_UntilBothAcknowledged()
    {
        // Arrange
        var sharedGate = new InMemorySettlementHoldGate();
        await using var compliance = new ComplianceApiWebApplicationFactory(sharedGate);
        await using var settlement = new SettlementApiWebApplicationFactory(sharedGate);

        var complianceClient = compliance.CreateClient();
        var settlementClient = settlement.CreateClient();

        var instruction = await CreateSettlementAsync(settlementClient, "cross-client-3");

        // Act - two Critical alerts for the same client
        var first = await RecordAlertAsync(
            complianceClient, "cross-order-3a", "cross-client-3", "WatchlistMatch",
            SurveillanceSeverity.Critical, "first");
        var second = await RecordAlertAsync(
            complianceClient, "cross-order-3b", "cross-client-3", "PositionLimit",
            SurveillanceSeverity.Critical, "second");

        // Assert - one acknowledgment leaves the client held (counter still > 0)
        Assert.True(sharedGate.IsHeld("cross-client-3"));
        await AcknowledgeAsync(complianceClient, first.AlertId);
        Assert.True(sharedGate.IsHeld("cross-client-3"));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await PostAsync(settlementClient, $"/api/settlement/instructions/{instruction.SettlementId}/confirm")).StatusCode);

        // Act - acknowledge the second
        await AcknowledgeAsync(complianceClient, second.AlertId);

        // Assert - only now is the hold released
        Assert.False(sharedGate.IsHeld("cross-client-3"));
        Assert.Equal(HttpStatusCode.NoContent,
            (await PostAsync(settlementClient, $"/api/settlement/instructions/{instruction.SettlementId}/confirm")).StatusCode);
    }

    [Fact]
    public async Task HeldClient_400BodyCarriesHoldReason()
    {
        // Arrange
        var sharedGate = new InMemorySettlementHoldGate();
        await using var compliance = new ComplianceApiWebApplicationFactory(sharedGate);
        await using var settlement = new SettlementApiWebApplicationFactory(sharedGate);

        var complianceClient = compliance.CreateClient();
        var settlementClient = settlement.CreateClient();

        var instruction = await CreateSettlementAsync(settlementClient, "cross-client-4");
        await RecordAlertAsync(
            complianceClient, "cross-order-4", "cross-client-4", "WatchlistMatch",
            SurveillanceSeverity.Critical, "watch list match");

        // Act
        var confirm = await PostAsync(settlementClient, $"/api/settlement/instructions/{instruction.SettlementId}/confirm");
        var body = await confirm.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert - the hold reason surfaces as a 400 with the gate's message
        Assert.Equal(HttpStatusCode.BadRequest, confirm.StatusCode);
        Assert.Contains("held by an unacknowledged critical compliance alert", body);
        Assert.Contains("cross-client-4", body);
    }

    // ---- helpers ----

    private static async Task<SettlementInstruction> CreateSettlementAsync(HttpClient client, string clientId)
    {
        var dto = new
        {
            TradeId = $"cross-trade-{clientId}",
            OrderId = $"cross-order-{clientId}",
            ClientId = clientId,
            InstrumentId = "EURUSD",
            Side = "Buy",
            ExecPrice = 1.0850m,
            ExecQty = 1_000_000m,
            Counterparty = "CLS-BANK-A",
            SsiReference = "SSI-100",
            Method = "Bilateral"
        };
        var response = await client.PostAsync("/api/settlement/instructions",
            new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);
        var created = await response.Content.ReadFromJsonAsync<SettlementInstruction>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(created);
        return created!;
    }

    private static async Task<SettlementInstruction> ReadInstructionAsync(HttpClient client, string settlementId)
    {
        var response = await client.GetAsync($"/api/settlement/instructions/{settlementId}", TestContext.Current.CancellationToken);
        var instruction = await response.Content.ReadFromJsonAsync<SettlementInstruction>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(instruction);
        return instruction!;
    }

    private static async Task<SurveillanceAlert> RecordAlertAsync(
        HttpClient complianceClient,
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
        var response = await complianceClient.PostAsync("/api/compliance/alerts",
            new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);
        var alert = await response.Content.ReadFromJsonAsync<SurveillanceAlert>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(alert);
        return alert!;
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string url) =>
        client.PostAsync(url, null!, TestContext.Current.CancellationToken);

    private static Task<HttpResponseMessage> PostFailAsync(HttpClient client, string settlementId, string reason) =>
        client.PostAsync($"/api/settlement/instructions/{settlementId}/fail",
            new StringContent(JsonSerializer.Serialize(new { Reason = reason }), Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

    private static async Task AcknowledgeAsync(HttpClient complianceClient, string alertId)
    {
        var response = await complianceClient.PostAsync(
            $"/api/compliance/alerts/{alertId}/acknowledge",
            new StringContent(string.Empty, Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }
}
