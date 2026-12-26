// cspell:ignore GBPUSD EURUSD twap

extern alias StrategyEngineApiProgram;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using OrderSide = BEX.StrategyEngine.Domain.OrderSide;
using BEX.StrategyEngine.Domain;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using TickAckDto = StrategyEngineApiProgram::BEX.StrategyEngine.Api.StrategyEngineEndpoints.TickAckDto;

namespace BEX.Integration.Tests;

/// <summary>
/// End-to-end integration tests for the StrategyEngine API endpoints.
/// Spins up the actual Minimal API host (its own Program.cs, reached through the
/// StrategyEngineApiProgram extern alias) and exercises the HTTP round-trips, including
/// the string-enum wire format ("Buy"/"Filled").
///
/// No repository doubles are registered on purpose. Unlike the Pricing/OMS hosts, the
/// StrategyEngine host never calls AddStrategyEngineApplication — Program.cs registers only
/// in-memory collaborators (price provider, assignment repository, strategy registries) — so
/// there is no Cloud SQL dependency to neutralise here, not even a dummy connection string.
///
/// These tests run against the host's dev-seeded strategy assignments (client-1 -> Spot for
/// quoting, client-1 -> Futures for execution), which is the same seed the workbench relies on.
/// Each test uses its own instrument id so the price provider — a singleton shared by every
/// request in the fixture — cannot leak state from one test into the next.
/// </summary>
public class StrategyEngineApiEndpointTests : IClassFixture<StrategyEngineApiWebApplicationFactory>
{
    private readonly HttpClient _client;

    // The host configures JsonStringEnumConverter, so enums travel as "Buy"/"Filled" rather than
    // 0/1, and ASP.NET serializes camelCase — client-side deserialization has to match both.
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public StrategyEngineApiEndpointTests(StrategyEngineApiWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task PostMarketDataEndpoint_ReturnsAcceptedWithTickAckDto()
    {
        // Arrange — the route binds TickDto (instrumentId/bid/offer); the timestamp is the
        // host's own UtcNow, so it is asserted as "at or after the request" rather than echoed.
        const string instrumentId = "SE-MKT-GBP-1";
        var sentAt = DateTimeOffset.UtcNow;
        var payload = new { InstrumentId = instrumentId, Bid = 1.2500m, Offer = 1.2501m };

        // Act
        var response = await _client.PostAsync(
            "/api/strategy-engine/market-data",
            new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        // Assert — 202 with the applied tick in the body, plus the per-instrument location.
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var location = response.Headers.Location;
        Assert.NotNull(location);
        // The endpoint hands Results.Accepted a relative location built without a leading slash
        // ("api/strategy-engine/market-data/{id}"), and ASP.NET Core keeps it relative rather than
        // rewriting it. Compare the path segment, tolerating either spelling.
        var locationPath = location.IsAbsoluteUri ? location.AbsolutePath : location.OriginalString;
        Assert.EndsWith($"api/strategy-engine/market-data/{instrumentId}", locationPath);

        var ack = await response.Content.ReadFromJsonAsync<TickAckDto>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(ack);
        Assert.Equal(instrumentId, ack.InstrumentId);
        Assert.Equal(1.2500m, ack.Bid);
        Assert.Equal(1.2501m, ack.Offer);
        Assert.True(ack.Timestamp.ToUniversalTime() >= sentAt);
    }

    [Fact]
    public async Task PostMarketDataEndpoint_RepeatedPost_EchoesEachSubmittedTick()
    {
        // Arrange — at-least-once delivery on one instrument: two posts, different prices.
        const string instrumentId = "SE-MKT-EUR-2";

        // Act
        var first = await PostMarketDataAsync(instrumentId, 1.0800m, 1.0801m);
        var second = await PostMarketDataAsync(instrumentId, 1.0810m, 1.0811m);

        // Assert — neither response is a cached body: each echoes the tick that request submitted,
        // and the later post's values are the ones now live in the shared price provider.
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);

        var firstAck = await ReadAckAsync(first);
        var secondAck = await ReadAckAsync(second);

        Assert.Equal(1.0800m, firstAck.Bid);
        Assert.Equal(1.0810m, secondAck.Bid);
        Assert.Equal(1.0811m, secondAck.Offer);
        Assert.NotEqual(firstAck.Bid, secondAck.Bid);

        // The strategy side sees only the newest tick for that instrument.
        var plan = await PostExecutionAsync("client-1", "Futures", "SE-EXEC-AFTER-TICK-2", instrumentId, OrderSide.Buy, 10m);
        Assert.Equal(secondAck.Offer, plan.ExecutedPrice);
    }

    [Fact]
    public async Task PostQuoteEndpoint_QuotesLatestTickMidWithRegisteredSpread()
    {
        // Arrange — quote through client-1's Spot assignment (mm-1, spread 0.0004). The instrument
        // gets its own tick first so the quote is derived from a known mid.
        const string instrumentId = "SE-QUOTE-EUR-3";
        const decimal bid = 1.0800m, offer = 1.0810m;
        await PostMarketDataAsync(instrumentId, bid, offer);

        var payload = new { ClientId = "client-1", InstrumentClass = "Spot", InstrumentId = instrumentId, RequestedSize = 100m };

        // Act
        var response = await _client.PostAsync(
            "/api/strategy-engine/quotes",
            new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        // Assert — 200 with a domain Quote, priced off the tick mid. The Spot assignment carries a
        // canary (mm-canary, spread 0.0002, weight 10), and the canary bucket uses
        // string.GetHashCode(), which is randomized per process — so both registered spreads are a
        // legal outcome. What must hold either way: the quote is symmetric around the tick mid.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var quote = await response.Content.ReadFromJsonAsync<Quote>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(quote);

        var tickMid = (bid + offer) / 2;
        Assert.Equal(instrumentId, quote.InstrumentId);
        Assert.Equal(tickMid, (quote.Bid + quote.Offer) / 2);
        Assert.True(
            quote.Offer - quote.Bid is 0.0004m or 0.0002m,
            $"Expected the registered spread (0.0004) or the canary spread (0.0002), got {quote.Offer - quote.Bid}.");
        Assert.True(quote.Bid < tickMid && quote.Offer > tickMid);
        Assert.NotEqual(default, quote.Timestamp);
    }

    [Fact]
    public async Task PostQuoteEndpoint_UnassignedClient_ReturnsBadRequest()
    {
        // Arrange — the host seeds assignments for client-1 only.
        var payload = new { ClientId = "client-2", InstrumentClass = "Spot", InstrumentId = "SE-QUOTE-NONE-4", RequestedSize = 100m };

        // Act
        var response = await _client.PostAsync(
            "/api/strategy-engine/quotes",
            new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        // Assert — the domain's "no assignment" failure surfaces as 400 with its own message.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("No strategy assignment found for client 'client-2'", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task PostExecutionEndpoint_BuyOrderWithNestedOrder_FillsAtOfferPrice()
    {
        // Arrange — client-1/Futures resolves to twap-1 (no canary on that assignment, so the
        // strategy choice is deterministic). The body nests the order, matching ExecutionRequestDto.
        const string instrumentId = "SE-EXEC-BUY-5";
        var ack = await PostMarketDataAckAsync(instrumentId, 1.4100m, 1.4107m);

        // Act
        var plan = await PostExecutionAsync("client-1", "Futures", "SE-ORDER-BUY-5", instrumentId, OrderSide.Buy, 250m);

        // Assert — twap fills the whole order at the offered price for a buy.
        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(250m, plan.ExecutedQty);
        Assert.Equal(ack.Offer, plan.ExecutedPrice);
        Assert.Null(plan.RejectionReason);
    }

    [Fact]
    public async Task PostExecutionEndpoint_SellOrderWithNestedOrder_FillsAtBidPrice()
    {
        // Arrange
        const string instrumentId = "SE-EXEC-SELL-6";
        var ack = await PostMarketDataAckAsync(instrumentId, 1.4100m, 1.4107m);

        // Act
        var plan = await PostExecutionAsync("client-1", "Futures", "SE-ORDER-SELL-6", instrumentId, OrderSide.Sell, 100m);

        // Assert — the sell side takes the bid, and status is the domain's Filled
        // (ExecutionStatus has no "Sold": Filled / PartiallyFilled / Rejected).
        Assert.NotNull(plan);
        Assert.Equal("SE-ORDER-SELL-6", plan.OrderId);
        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(100m, plan.ExecutedQty);
        Assert.Equal(ack.Bid, plan.ExecutedPrice);
        Assert.Null(plan.RejectionReason);
    }

    [Fact]
    public async Task PostExecutionEndpoint_UnassignedClient_ReturnsBadRequest()
    {
        // Arrange — client-2 has no assignment in the host's dev seed.
        var response = await _client.PostAsync(
            "/api/strategy-engine/executions",
            new StringContent(
                JsonSerializer.Serialize(new
                {
                    ClientId = "client-2",
                    InstrumentClass = "Futures",
                    Order = new { OrderId = "SE-ORDER-NONE-7", InstrumentId = "EURUSD", Side = "Buy", Qty = 100m }
                }),
                Encoding.UTF8,
                "application/json"),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("No strategy assignment found for client 'client-2'", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task PostExecutionEndpoint_InstrumentWithoutMarketData_ReturnsBadRequest()
    {
        // Arrange — valid client/instrument class, but no tick was ever published for this instrument.
        var response = await _client.PostAsync(
            "/api/strategy-engine/executions",
            new StringContent(
                JsonSerializer.Serialize(new
                {
                    ClientId = "client-1",
                    InstrumentClass = "Futures",
                    Order = new { OrderId = "SE-ORDER-NODATA-8", InstrumentId = "SE-EXEC-NODATA-8", Side = "Buy", Qty = 10m }
                }),
                Encoding.UTF8,
                "application/json"),
            TestContext.Current.CancellationToken);

        // Assert — the price provider's failure maps to 400 too, not an opaque 500.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("No market data received yet", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task GetExecutionPlanEndpoint_ReRunsSeededAssignmentForWorkbenchOrder()
    {
        // Arrange — the lookup route is a workbench stand-in: it re-runs the fixed
        // client-1/Futures assignment against a fixed GBPUSD buy of 250. Publishing a GBPUSD tick
        // first (tests in a class run sequentially) pins the price it must return.
        const string orderId = "SE-PLAN-9";
        var ack = await PostMarketDataAckAsync("GBPUSD", 1.5000m, 1.5007m);

        // Act
        var response = await _client.GetAsync(
            $"/api/strategy-engine/executions/{orderId}",
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var plan = await response.Content.ReadFromJsonAsync<ExecutionPlan>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(plan);
        Assert.Equal(orderId, plan.OrderId);
        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(250m, plan.ExecutedQty);
        Assert.Equal(ack.Offer, plan.ExecutedPrice);
    }

    // ---- request helpers ---------------------------------------------------------------

    private async Task<HttpResponseMessage> PostMarketDataAsync(string instrumentId, decimal bid, decimal offer) =>
        await _client.PostAsync(
            "/api/strategy-engine/market-data",
            new StringContent(
                JsonSerializer.Serialize(new { InstrumentId = instrumentId, Bid = bid, Offer = offer }),
                Encoding.UTF8,
                "application/json"),
            TestContext.Current.CancellationToken);

    private async Task<TickAckDto> PostMarketDataAckAsync(string instrumentId, decimal bid, decimal offer)
    {
        var response = await PostMarketDataAsync(instrumentId, bid, offer);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return await ReadAckAsync(response);
    }

    private static async Task<TickAckDto> ReadAckAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<TickAckDto>(_jsonOptions, TestContext.Current.CancellationToken)
        ?? throw new JsonException("Expected a TickAckDto body in the market-data response.");

    private async Task<ExecutionPlan> PostExecutionAsync(
        string clientId,
        string instrumentClass,
        string orderId,
        string instrumentId,
        OrderSide side,
        decimal qty)
    {
        // Nested Order, exactly as ExecutionRequestDto(ClientId, InstrumentClass, OrderDto) declares it.
        var payload = new { ClientId = clientId, InstrumentClass = instrumentClass, Order = new { OrderId = orderId, InstrumentId = instrumentId, Side = side.ToString(), Qty = qty } };

        var response = await _client.PostAsync(
            "/api/strategy-engine/executions",
            new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var plan = await response.Content.ReadFromJsonAsync<ExecutionPlan>(_jsonOptions, TestContext.Current.CancellationToken);
        return plan ?? throw new JsonException("Expected an ExecutionPlan body in the execution response.");
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        return body.TryGetProperty("error", out var error) ? error.GetString() ?? string.Empty : body.ToString();
    }
}

/// <summary>
/// Spins up the StrategyEngine Minimal API host through its own entry point. The alias is what
/// keeps this Program apart from the six other aliased API hosts the project already references.
///
/// Unlike the other endpoint fixtures in this project, it overrides nothing and sets no dummy
/// ConnectionStrings:BexSql: Program.cs never calls AddStrategyEngineApplication, so no SQL
/// infrastructure is registered to fail at host build time. The host's in-memory price provider
/// (seeded with EURUSD/GBPUSD dev ticks) and its client-1 assignments are used as wired.
/// </summary>
public class StrategyEngineApiWebApplicationFactory : WebApplicationFactory<StrategyEngineApiProgram::Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Deliberately no UseSetting / ConfigureTestServices overrides — see the type summary.
        // Kept as the extension point for the day StrategyEngine grows SQL-backed repositories.
    }
}
