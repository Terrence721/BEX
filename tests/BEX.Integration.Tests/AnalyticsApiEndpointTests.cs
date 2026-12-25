// cspell:ignore EURUSD GBPUSD USDJPY

extern alias AnalyticsApiProgram;

using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using BEX.Analytics.Domain;
using BEX.Analytics.Infrastructure;
using BEX.Analytics.Infrastructure.Publishers;
using BEX.Integration.Tests.InMemory;

namespace BEX.Integration.Tests;

/// <summary>
/// End-to-end integration tests for the Analytics API endpoints.
/// Spins up the actual Minimal API host and tests HTTP request/response round-trips.
/// No GCP dependencies — all data flows through in-memory repositories.
/// </summary>
public class AnalyticsApiEndpointTests : IClassFixture<AnalyticsApiWebApplicationFactory>
{
    private readonly AnalyticsApiWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public AnalyticsApiEndpointTests(AnalyticsApiWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task RecordTcaEndpoint_ReturnsTcaRecord()
    {
        // Arrange
        var dto = new
        {
            TradeId = "tca-001",
            OrderId = "ord-001",
            ClientId = "client-1",
            InstrumentId = "EURUSD",
            ArrivalPrice = 1.0780m,
            ExecutionPrice = 1.0785m,
            Quantity = 1_000_000m,
            Commission = 25m
        };
        var dtoJson = JsonSerializer.Serialize(dto);
        var content = new StringContent(dtoJson, Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/analytics/tca", content, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var record = await response.Content.ReadFromJsonAsync<TcaRecord>(TestContext.Current.CancellationToken);
        Assert.NotNull(record);
        Assert.Equal("tca-001", record.TradeId);
        Assert.Equal("EURUSD", record.InstrumentId);
        Assert.Equal("client-1", record.ClientId);
    }

    [Fact]
    public async Task GetTcaByClientEndpoint_ReturnsTcaRecordsForClient()
    {
        // Arrange - first record a TCA event
        var dto = new
        {
            TradeId = "tca-002",
            OrderId = "ord-002",
            ClientId = "client-a",
            InstrumentId = "GBPUSD",
            ArrivalPrice = 1.2500m,
            ExecutionPrice = 1.2510m,
            Quantity = 500_000m,
            Commission = 10m
        };
        var dtoJson = JsonSerializer.Serialize(dto);
        var postContent = new StringContent(dtoJson, Encoding.UTF8, "application/json");
        await _client.PostAsync("/api/analytics/tca", postContent, TestContext.Current.CancellationToken);

        // Act
        var getContent = new StringContent("", Encoding.UTF8, "application/json");
        var response = await _client.GetAsync("/api/analytics/tca/client/client-a", TestContext.Current.CancellationToken);
        var responseJson = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var records = JsonSerializer.Deserialize<List<TcaRecord>>(responseJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(records);
        Assert.Single(records);
        Assert.Equal("client-a", records[0].ClientId);
        Assert.Equal("GBPUSD", records[0].InstrumentId);
    }

    [Fact]
    public async Task GetTcaSummaryByClientEndpoint_ReturnsSummary()
    {
        // Arrange - record multiple TCA events for same client
        for (int i = 0; i < 3; i++)
        {
            var dto = new
            {
                TradeId = $"tca-{i:003}",
                OrderId = $"ord-{i:003}",
                ClientId = "client-b",
                InstrumentId = "USDJPY",
                ArrivalPrice = 150.00m + i,
                ExecutionPrice = 150.10m + i,
                Quantity = 100_000m,
                Commission = 5m
            };
            var dtoJson = JsonSerializer.Serialize(dto);
            var postContent = new StringContent(dtoJson, Encoding.UTF8, "application/json");
            await _client.PostAsync("/api/analytics/tca", postContent, TestContext.Current.CancellationToken);
        }

        // Act
        var summaryJson = "";
        var response = await _client.GetAsync("/api/analytics/tca/client/client-b/summary", TestContext.Current.CancellationToken);
        if (response.IsSuccessStatusCode)
        {
            summaryJson = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.True(response.IsSuccessStatusCode);
        var summary = JsonSerializer.Deserialize<TcaSummary>(summaryJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(summary);
        Assert.Equal("client-b", summary!.Key);
        Assert.Equal(3, summary.TradeCount);
        Assert.True(summary.AverageSlippageBps > 0);
    }

    [Fact]
    public async Task GetTcaSummaryByInstrumentEndpoint_ReturnsSummary()
    {
        // Arrange - record TCA events for same instrument
        for (int i = 0; i < 3; i++)
        {
            var dto = new
            {
                TradeId = $"tca-{i:004}",
                OrderId = $"ord-{i:004}",
                ClientId = "client-c",
                InstrumentId = "AAPL",
                ArrivalPrice = 190.00m + i,
                ExecutionPrice = 190.15m + i,
                Quantity = 10_000m,
                Commission = 1m
            };
            var dtoJson = JsonSerializer.Serialize(dto);
            var postContent = new StringContent(dtoJson, Encoding.UTF8, "application/json");
            await _client.PostAsync("/api/analytics/tca", postContent, TestContext.Current.CancellationToken);
        }

        // Act
        var summaryJson = "";
        var response = await _client.GetAsync("/api/analytics/tca/instrument/AAPL/summary", TestContext.Current.CancellationToken);
        if (response.IsSuccessStatusCode)
        {
            summaryJson = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.True(response.IsSuccessStatusCode);
        var summary = JsonSerializer.Deserialize<TcaSummary>(summaryJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(summary);
        Assert.Equal("AAPL", summary!.Key);
        Assert.Equal(3, summary.TradeCount);
    }

    [Fact]
    public async Task RecordTcaEndpoint_PublishesATcaEventIntoTheStreamingPipeline()
    {
        // The Load-bearing half of Phase 6.4 that the endpoint exercises: recording
        // a fill over HTTP must stream a TcaEvent (with the TCA math pre-computed)
        // into the publisher that stands in for the bex-tca-events topic, so the
        // BigQuery dashboards only aggregate.
        // cspell:ignore GBPUSD
        var dtoJson = JsonSerializer.Serialize(new
        {
            TradeId = "tca-400",
            OrderId = "ord-400",
            ClientId = "client-stream",
            InstrumentId = "GBPUSD",
            ArrivalPrice = 2.0000m,
            ExecutionPrice = 2.0010m,
            Quantity = 1_000_000m,
            Commission = 25m
        });
        var content = new StringContent(dtoJson, Encoding.UTF8, "application/json");

        var response = await _client.PostAsync("/api/analytics/tca", content, TestContext.Current.CancellationToken);
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);

        // The shared in-memory publisher (singleton across requests) captured exactly
        // one event, and it carries the pre-computed dashboard fields.
        var publisher = _factory.InMemoryTcaEventPublisher;
        var events = publisher.Published.Where(e => e.TradeId == "tca-400").ToList();
        Assert.Single(events);
        var ev = events[0];
        Assert.Equal("client-stream", ev.ClientId);
        Assert.Equal(0.0010m, ev.ExecutionPrice - ev.ArrivalPrice);
        Assert.Equal(5m, ev.SlippageBps);                    // 0.001 / 2.0 × 10000
        Assert.Equal(1025m, ev.ImplementationShortfall);      // 0.001 × 1e6 + 25
        Assert.Equal(5.125m, ev.ImplementationShortfallBps);  // 1025 / 2e6 × 10000
        Assert.True(ev.AtUtc > DateTimeOffset.MinValue);       // stamped with the record's ExecutedAt
    }

    // --- error paths ---

    [Fact]
    public async Task RecordTcaEndpoint_MissingRequiredFields_Returns400()
    {
        // An anonymous type with no required record fields deserializes to a
        // RecordTcaRequest with null required strings → 400 (no record persisted).
        var dtoJson = JsonSerializer.Serialize(new { ArrivalPrice = 1.0m });
        var content = new StringContent(dtoJson, Encoding.UTF8, "application/json");

        var response = await _client.PostAsync("/api/analytics/tca", content, TestContext.Current.CancellationToken);

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
        // The 400 must not have persisted a record for an unknown client.
        var check = await _client.GetAsync("/api/analytics/tca/client/unknown-400", TestContext.Current.CancellationToken);
        Assert.Equal(System.Net.HttpStatusCode.OK, check.StatusCode);
        var records = await check.Content.ReadFromJsonAsync<List<TcaRecord>>(TestContext.Current.CancellationToken);
        Assert.Empty(records!);
    }

    [Fact]
    public async Task GetTcaByClientEndpoint_UnknownClient_ReturnsEmptyList()
    {
        var response = await _client.GetAsync("/api/analytics/tca/client/no-such-client", TestContext.Current.CancellationToken);

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var records = await response.Content.ReadFromJsonAsync<List<TcaRecord>>(TestContext.Current.CancellationToken);
        Assert.NotNull(records);
        Assert.Empty(records);
    }

    [Fact]
    public async Task GetTcaSummaryByClientEndpoint_UnknownClient_ReturnsZeroedSummary()
    {
        var response = await _client.GetAsync("/api/analytics/tca/client/no-such-client/summary", TestContext.Current.CancellationToken);

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var summaryJson = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var summary = JsonSerializer.Deserialize<TcaSummary>(summaryJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(summary);
        Assert.Equal("no-such-client", summary!.Key);
        Assert.Equal(0, summary.TradeCount);
        Assert.Equal(0m, summary.TotalImplementationShortfall);
        Assert.Equal(0m, summary.TotalCommission);
    }
}

/// <summary>
/// Custom WebApplicationFactory that spins up the Analytics.Minimal API host
/// using the same Program.cs entry point. In-memory repositories are used
/// by default — no GCP dependencies required for integration tests.
/// </summary>
public class AnalyticsApiWebApplicationFactory : WebApplicationFactory<AnalyticsApiProgram::Program>
{
    // The hold gate can be injected so a cross-context interaction test shares one
    // bridge instance between the Analytics and Risk hosts; without one a
    // private bridge is used, leaving the existing endpoint tests unaffected.
    // xUnit resolves the class fixture via the parameterless constructor, so the
    // injectable form is a separate internal constructor.
    private readonly TcaRiskBreachBridge _bridge;

    public AnalyticsApiWebApplicationFactory() : this(new TcaRiskBreachBridge(
        // The Risk bridge needs an IRiskExecutionCorrelationConsumer; we let DI resolve it
        // when the factory is constructed via the internal ctor. The parameterless ctor
        // passes a no-op consumer that bridges won't actually use in endpoint tests.
        new BEX.Risk.Infrastructure.Correlation.InMemoryRiskExecutionCorrelationConsumer(
            new BEX.Integration.Tests.InMemory.InMemoryRiskLimitRepository(),
            new BEX.Integration.Tests.InMemory.InMemoryRiskBreachRepository())))

    {
    }

    internal AnalyticsApiWebApplicationFactory(TcaRiskBreachBridge bridge)
    {
        _bridge = bridge;
    }

    /// <summary>
    /// Singleton event publisher (a test double for the bex-tca-events topic)
    /// so tests can assert on the TcaEvents streamed by the running API host.
    /// </summary>
    public TcaRiskBreachBridge InMemoryTcaEventPublisher => _bridge;

    /// <summary>
    /// Test-side bridge that maps Analytics TCA events into Risk correlation
    /// breaches. Registered as a singleton so the same bridge instance is shared
    /// across requests, enforcing at-least-once delivery of correlated trade IDs.
    /// </summary>
    public TcaRiskBreachBridge TcaRiskBreachBridge => _bridge;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            var sharedRepo = new BEX.Analytics.Infrastructure.InMemoryTcaRepository();
            services.AddSingleton<ITcaRepository>(sharedRepo);
            // The infrastructure registers ITcaEventPublisher as scoped (a fresh
            // instance per request scope); pinning a singleton here lets tests
            // observe every TcaEvent the host streamed across HTTP requests.
            services.AddSingleton<ITcaEventPublisher>(_bridge);
            // Register the test-side bridge so that when the Analytics API publishes
            // a TCA event, it is automatically correlated against the client's active
            // risk limits and RiskBreach records are raised (or not, if clean).
            services.AddSingleton(_bridge);
        });
    }
}