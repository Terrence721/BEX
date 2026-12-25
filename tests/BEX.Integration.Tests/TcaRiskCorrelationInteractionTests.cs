extern alias AnalyticsApiProgram;
extern alias RiskApiProgram;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BEX.Analytics.Domain;
using BEX.Integration.Tests.InMemory;
using BEX.Risk.Domain;

namespace BEX.Integration.Tests;

/// <summary>
/// Cross-context integration tests for the TCA→Risk breach correlation obligation:
/// a fill that breaches a client's active risk limit raises a <see cref="RiskBreach"/>
/// visible through the Risk HTTP surface. The bounded contexts stay strictly isolated
/// in production code — Analytics exposes a publisher port and a wire record (TcaEvent);
/// Risk exposes an abstract correlation port (IRiskExecutionCorrelationConsumer). This
/// test-side <c>TcaRiskBreachBridge</c> is where the two meet: one shared
/// <see cref="TcaRiskBreachBridge"/> instance is handed to both the Analytics host
/// (as the publisher's target) and the Risk host (as the consumer), so a breaching
/// fill raised through the Analytics HTTP surface is observed through the Risk
/// HTTP surface.
///
/// Only fills that breach a limit raise a breach (matching the Compliance→Settlement
/// model where only Critical alerts raise a hold). An at-least-once delivery
/// guarantee is enforced via a HashSet of correlated trade IDs shared with the
/// consumer.
/// </summary>
public class TcaRiskCorrelationInteractionTests
{
    // ASP.NET serializes enums as strings and JSON in camelCase, so client-side
    // deserialization must be case-insensitive and understand string enums.
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task BreachingFill_RaisesRiskBreach_VisibleThroughRiskSurface()
    {
        // Arrange - one bridge shared by both hosts; the analytics bridge feeds it
        var sharedBridge = new TcaRiskBreachBridge(
            new BEX.Integration.Tests.InMemory.InMemoryRiskLimitRepository(),
            new BEX.Integration.Tests.InMemory.InMemoryRiskBreachRepository());
        await using var analytics = new AnalyticsApiWebApplicationFactory(sharedBridge);
        await using var risk = new RiskApiWebApplicationFactory(sharedBridge);

        var analyticsClient = analytics.CreateClient();
        var riskClient = risk.CreateClient();

        // A 1_000_000 position limit against which a 1_500_000 fill breaches at 1.5× → Critical
        // cspell:disable-next-line
        await SetLimitAsync(riskClient, "cross-limit-1", "cross-client-1", "EURUSD", 1_000_000m);

        // Record a TCA fill that breaches the limit
        // cspell:disable-next-line
        await RecordTcaAsync(analyticsClient, "cross-fill-1", "cross-client-1", "EURUSD",
            1_500_000m);

        // Assert - the bridge recorded a Critical risk breach
        var breaches = await GetBreachesAsync(riskClient, "/api/risk/breaches/unacknowledged");
        Assert.Contains(breaches, b => b.Severity == RiskSeverity.Critical &&
            b.CheckType == RiskCheckType.PositionLimit);
    }

    [Fact]
    public async Task CleanFill_DoesNotRaiseRiskBreach()
    {
        // Arrange - one bridge shared by both hosts; a clean fill
        var sharedBridge = new TcaRiskBreachBridge(
            new BEX.Integration.Tests.InMemory.InMemoryRiskLimitRepository(),
            new BEX.Integration.Tests.InMemory.InMemoryRiskBreachRepository());
        await using var analytics = new AnalyticsApiWebApplicationFactory(sharedBridge);
        await using var risk = new RiskApiWebApplicationFactory(sharedBridge);

        var analyticsClient = analytics.CreateClient();
        var riskClient = risk.CreateClient();

        // A 2_000_000 position limit against which a 1_000_000 fill stays clean
        // cspell:disable-next-line
        await SetLimitAsync(riskClient, "cross-limit-2", "cross-client-2", "EURUSD", 2_000_000m);

        // cspell:disable-next-line
        await RecordTcaAsync(analyticsClient, "cross-fill-2", "cross-client-2", "EURUSD",
            1_000_000m);

        // Assert - no breach was raised
        var breaches = await GetBreachesAsync(riskClient, "/api/risk/breaches/unacknowledged");
        Assert.Empty(breaches);
    }

    [Fact]
    public async Task TwoBreachingFills_CriticalSeverity_AtLeastOnceDedupe()
    {
        // Arrange - one bridge shared by both hosts; two fills breaching the same limit
        var sharedBridge = new TcaRiskBreachBridge(
            new BEX.Integration.Tests.InMemory.InMemoryRiskLimitRepository(),
            new BEX.Integration.Tests.InMemory.InMemoryRiskBreachRepository());
        await using var analytics = new AnalyticsApiWebApplicationFactory(sharedBridge);
        await using var risk = new RiskApiWebApplicationFactory(sharedBridge);

        var analyticsClient = analytics.CreateClient();
        var riskClient = risk.CreateClient();

        // A 1_000_000 position limit that both fills breach
        // cspell:disable-next-line
        await SetLimitAsync(riskClient, "cross-limit-3", "cross-client-3", "EURUSD", 1_000_000m);

        // Two fills with the SAME trade id → the second is deduped (at-least-once)
        // cspell:disable-next-line
        await RecordTcaAsync(analyticsClient, "cross-fill-3a", "cross-client-3", "EURUSD",
            1_500_000m);
        // cspell:disable-next-line
        await RecordTcaAsync(analyticsClient, "cross-fill-3a", "cross-client-3", "EURUSD",
            1_200_000m); // same TradeId → deduped

        // Assert - only one Critical breach recorded (at-least-once dedupe)
        var breaches = await GetBreachesAsync(riskClient, "/api/risk/breaches/unacknowledged");
        Assert.Single(breaches);
        Assert.Equal(RiskSeverity.Critical, breaches[0].Severity);
        Assert.Equal(RiskCheckType.PositionLimit, breaches[0].CheckType);
    }

    [Fact]
    public async Task WarningFill_RaisesWarningBreach()
    {
        // Arrange - one bridge shared by both hosts; a fill that triggers Warning not Critical
        var sharedBridge = new TcaRiskBreachBridge(
            new BEX.Integration.Tests.InMemory.InMemoryRiskLimitRepository(),
            new BEX.Integration.Tests.InMemory.InMemoryRiskBreachRepository());
        await using var analytics = new AnalyticsApiWebApplicationFactory(sharedBridge);
        await using var risk = new RiskApiWebApplicationFactory(sharedBridge);

        var analyticsClient = analytics.CreateClient();
        var riskClient = risk.CreateClient();

        // A 1_000_000 position limit; a 1_200_000 fill breaches at 1.2× → Warning
        // cspell:disable-next-line
        await SetLimitAsync(riskClient, "cross-limit-4", "cross-client-4", "EURUSD", 1_000_000m);

        // cspell:disable-next-line
        await RecordTcaAsync(analyticsClient, "cross-fill-4", "cross-client-4", "EURUSD",
            1_200_000m);

        // Assert - breach with Warning severity
        var breaches = await GetBreachesAsync(riskClient, "/api/risk/breaches/unacknowledged");
        Assert.Single(breaches);
        Assert.Equal(RiskSeverity.Warning, breaches[0].Severity);
        Assert.Equal(RiskCheckType.PositionLimit, breaches[0].CheckType);
    }

    // ---- helpers ----

    private static async Task SetLimitAsync(HttpClient riskClient, string limitId, string clientId,
        string instrumentId, decimal limitValue)
    {
        var dto = new
        {
            LimitId = limitId,
            ClientId = clientId,
            InstrumentId = instrumentId,
            LimitType = "PositionLimit",
            LimitValue = limitValue,
            IsActive = true
        };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");
        var response = await riskClient.PostAsync("/api/risk/limits", content, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private static async Task RecordTcaAsync(HttpClient analyticsClient, string tradeId,
        string clientId, string instrumentId, decimal notional)
    {
        var dto = new
        {
            TradeId = tradeId,
            OrderId = $"ord-{tradeId}",
            ClientId = clientId,
            InstrumentId = instrumentId,
            ArrivalPrice = 1.0780m,
            ExecutionPrice = 1.0800m,
            Quantity = notional / 1.08m,
            Commission = 25m
        };
        var dtoJson = JsonSerializer.Serialize(dto);
        var content = new StringContent(dtoJson, Encoding.UTF8, "application/json");
        await analyticsClient.PostAsync("/api/analytics/tca", content, TestContext.Current.CancellationToken);
    }

    private static async Task<List<RiskBreach>> GetBreachesAsync(HttpClient riskClient, string url)
    {
        var response = await riskClient.GetAsync(url, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var breaches = await response.Content.ReadFromJsonAsync<List<RiskBreach>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(breaches);
        return breaches;
    }
}