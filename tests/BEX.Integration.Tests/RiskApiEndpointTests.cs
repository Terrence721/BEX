// cspell:ignore EURUSD GBPUSD AAPL

extern alias RiskApiProgram;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BEX.Risk.Domain;
using BEX.Integration.Tests.InMemory;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace BEX.Integration.Tests;

/// <summary>
/// End-to-end integration tests for the Risk API endpoints.
/// Spins up the actual Minimal API host and tests HTTP request/response round-trips.
/// No Cloud SQL dependency — risk repositories are replaced with in-memory doubles
/// registered as singletons so data persists across requests.
/// </summary>
public class RiskApiEndpointTests : IClassFixture<RiskApiWebApplicationFactory>
{
    private readonly RiskApiWebApplicationFactory _factory;
    private readonly HttpClient _client;

    // ASP.NET serializes enums as strings ("Pass"/"CreditLimit") and JSON in camelCase
    // (orderId, clientId, etc.), so client-side deserialization must be
    // case-insensitive and understand string enums.
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public RiskApiEndpointTests(RiskApiWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CheckRiskEndpoint_ReturnsRiskChecks()
    {
        // Arrange - create order and client first via OMS (or just rely on risk service's
        // lookup-through behavior; risk checks can be created for any order/client)
        // Actually, the risk service doesn't validate order/client existence — it just
        // returns checks based on the in-memory rules. We'll submit directly.
        var dto = new
        {
            OrderId = "risk-order-1",
            ClientId = "risk-client-1",
            InstrumentId = "EURUSD",
            CheckType = "CreditLimit"
        };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/risk/check", content, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var checks = await response.Content.ReadFromJsonAsync<List<RiskCheck>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(checks);
        Assert.NotEmpty(checks);
        Assert.All(checks, c =>
        {
            Assert.Equal("risk-order-1", c.OrderId);
            Assert.Equal("risk-client-1", c.ClientId);
            Assert.Equal("EURUSD", c.InstrumentId);
            Assert.Equal(RiskCheckType.CreditLimit, c.CheckType);
            Assert.Equal(RiskStatus.Pass, c.Status);
        });
    }

    [Fact]
    public async Task CheckRiskEndpoint_UnknownCheckType_ReturnsAllChecks()
    {
        // Arrange
        var dto = new
        {
            OrderId = "risk-order-2",
            ClientId = "risk-client-2",
            InstrumentId = "GBPUSD"
            // no CheckType — should run all risk rules
        };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/risk/check", content, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var checks = await response.Content.ReadFromJsonAsync<List<RiskCheck>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(checks);
        // Multiple risk rules should run (CreditLimit, MaxOrderSize, PositionLimit, KillSwitch)
        Assert.True(checks.Count >= 3);
    }

    [Fact]
    public async Task GetRiskChecksByOrderEndpoint_ReturnsChecks()
    {
        // Arrange
        await CheckRiskAsync("risk-order-3", "risk-client-3", "AAPL", RiskCheckType.MaxOrderSize);

        // Act
        var response = await _client.GetAsync("/api/risk/checks/order/risk-order-3", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var checks = await response.Content.ReadFromJsonAsync<List<RiskCheck>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(checks);
        Assert.Single(checks);
        Assert.Equal("risk-order-3", checks![0].OrderId);
        Assert.Equal(RiskCheckType.MaxOrderSize, checks[0].CheckType);
    }

    [Fact]
    public async Task GetRiskChecksByOrderEndpoint_UnknownOrder_ReturnsEmpty()
    {
        // Act
        var response = await _client.GetAsync("/api/risk/checks/order/does-not-exist", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var checks = await response.Content.ReadFromJsonAsync<List<RiskCheck>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(checks);
        Assert.Empty(checks);
    }

    [Fact]
    public async Task GetRiskChecksByClientEndpoint_ReturnsChecks()
    {
        // Arrange
        await CheckRiskAsync("risk-order-4", "risk-client-4", "EURUSD", RiskCheckType.CreditLimit);
        await CheckRiskAsync("risk-order-5", "risk-client-4", "GBPUSD", RiskCheckType.MaxOrderSize);

        // Act
        var response = await _client.GetAsync("/api/risk/checks/client/risk-client-4", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var checks = await response.Content.ReadFromJsonAsync<List<RiskCheck>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(checks);
        Assert.Equal(2, checks.Count);
        Assert.All(checks, c => Assert.Equal("risk-client-4", c.ClientId));
    }

    [Fact]
    public async Task GetRiskChecksByStatusEndpoint_ReturnsChecks()
    {
        // Arrange
        await CheckRiskAsync("risk-order-6", "risk-client-5", "EURUSD", RiskCheckType.KillSwitch);

        // Act
        var response = await _client.GetAsync("/api/risk/checks/status/Pass", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var checks = await response.Content.ReadFromJsonAsync<List<RiskCheck>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(checks);
        Assert.Contains(checks, c => c.OrderId == "risk-order-6" && c.Status == RiskStatus.Pass);
    }

    [Fact]
    public async Task GetActiveRiskLimitsEndpoint_ReturnsLimits()
    {
        // Arrange
        var limit = new RiskLimit(
            "limit-1",
            "risk-client-6",
            "EURUSD",
            RiskLimitType.PositionLimit,
            1_000_000m,
            true,
            DateTimeOffset.UtcNow);
        var result = await SetRiskLimitAsync(limit);

        // Act
        var response = await _client.GetAsync("/api/risk/limits/client/risk-client-6", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var limits = await response.Content.ReadFromJsonAsync<List<RiskLimit>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(limits);
        Assert.Single(limits);
        Assert.Equal("limit-1", limits![0].LimitId);
        Assert.Equal("risk-client-6", limits[0].ClientId);
        Assert.Equal("EURUSD", limits[0].InstrumentId);
        Assert.Equal(RiskLimitType.PositionLimit, limits[0].LimitType);
        Assert.Equal(1_000_000m, limits[0].LimitValue);
        Assert.True(limits[0].IsActive);
    }

    [Fact]
    public async Task GetActiveRiskLimitsEndpoint_WithInstrumentFilter_ReturnsMatching()
    {
        // Arrange
        await SetRiskLimitAsync(new RiskLimit(
            "limit-2", "risk-client-7", "EURUSD", RiskLimitType.PositionLimit, 1_000_000m, true, DateTimeOffset.UtcNow));
        await SetRiskLimitAsync(new RiskLimit(
            "limit-3", "risk-client-7", "GBPUSD", RiskLimitType.PositionLimit, 2_000_000m, true, DateTimeOffset.UtcNow));

        // Act
        var response = await _client.GetAsync("/api/risk/limits/client/risk-client-7?instrumentId=EURUSD", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var limits = await response.Content.ReadFromJsonAsync<List<RiskLimit>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(limits);
        Assert.Single(limits);
        Assert.Equal("EURUSD", limits![0].InstrumentId);
    }

    [Fact]
    public async Task SetRiskLimitEndpoint_CreatesLimit()
    {
        // Arrange
        var limit = new RiskLimit(
            "limit-4",
            "risk-client-8",
            "AAPL",
            RiskLimitType.MaxOrderSize,
            500_000m,
            true,
            DateTimeOffset.UtcNow);

        // Act
        var response = await _client.PostAsync("/api/risk/limits",
            new StringContent(JsonSerializer.Serialize(limit), Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<RiskLimit>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(created);
        Assert.Equal("limit-4", created.LimitId);
        Assert.Equal("risk-client-8", created.ClientId);
        Assert.Equal("AAPL", created.InstrumentId);
        Assert.Equal(RiskLimitType.MaxOrderSize, created.LimitType);
        Assert.Equal(500_000m, created.LimitValue);
        Assert.True(created.IsActive);
    }

    [Fact]
    public async Task SetRiskLimitEndpoint_DuplicateId_UpdatesLimit()
    {
        // Arrange
        var limit = new RiskLimit(
            "limit-5",
            "risk-client-9",
            "EURUSD",
            RiskLimitType.PositionLimit,
            1_000_000m,
            true,
            DateTimeOffset.UtcNow);
        await SetRiskLimitAsync(limit);

        // Act - same id posted again with a new value
        var response = await _client.PostAsync("/api/risk/limits",
            new StringContent(JsonSerializer.Serialize(limit), Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        // Assert - create-or-update: 200, the limit is updated in place, not duplicated
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<RiskLimit>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(updated);
        Assert.Equal(1_000_000m, updated.LimitValue);

        var all = await _client.GetAsync("/api/risk/limits/client/risk-client-9", TestContext.Current.CancellationToken);
        var list = await all.Content.ReadFromJsonAsync<List<RiskLimit>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(list);
        Assert.Single(list);
    }

    [Fact]
    public async Task RemoveRiskLimitEndpoint_RemovesLimit()
    {
        // Arrange
        var limit = new RiskLimit(
            "limit-6",
            "risk-client-10",
            "GBPUSD",
            RiskLimitType.MaxOrderSize,
            1_500_000m,
            true,
            DateTimeOffset.UtcNow);
        await SetRiskLimitAsync(limit);

        // Act
        var response = await _client.DeleteAsync("/api/risk/limits/limit-6", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        // Verify gone
        var getResponse = await _client.GetAsync("/api/risk/limits/client/risk-client-10", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var limits = await getResponse.Content.ReadFromJsonAsync<List<RiskLimit>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(limits);
        Assert.Empty(limits);
    }

    [Fact]
    public async Task RemoveRiskLimitEndpoint_UnknownLimit_ReturnsNotFound()
    {
        // Act
        var response = await _client.DeleteAsync("/api/risk/limits/does-not-exist", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CalculateCapitalEndpoint_ReturnsBaselIIIResult()
    {
        // Arrange
        var dto = new
        {
            ClientId = "risk-client-11",
            ExposureAtDefault = 10_000_000m,
            RiskWeight = 0.50m // 50% risk weight
        };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/risk/capital", content, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var capital = await response.Content.ReadFromJsonAsync<BaselIIICapital>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(capital);
        Assert.Equal("risk-client-11", capital.ClientId);
        Assert.Equal(10_000_000m, capital.ExposureAtDefault);
        Assert.Equal(0.50m, capital.RiskWeight);
        Assert.Equal(400_000m, capital.RequiredCapital); // 10M * 0.50 * 0.08 (Basel III minimum capital ratio)
    }

    [Fact]
    public async Task GetUnacknowledgedRiskBreachesEndpoint_ReturnsOnlyUnacknowledged()
    {
        // Arrange - one open breach, one already acknowledged
        _factory.InMemoryBreachRepository.Add(new RiskBreach(
            "breach-101", "risk-order-14", "risk-client-14", "EURUSD",
            RiskCheckType.PositionLimit, RiskSeverity.Critical, "Position exceeds limit",
            1_000_000m, 1_500_000m, DateTimeOffset.UtcNow));
        _factory.InMemoryBreachRepository.Add(new RiskBreach(
            "breach-102", "risk-order-14", "risk-client-14", "GBPUSD",
            RiskCheckType.CreditLimit, RiskSeverity.Warning, "Credit limit nearly reached",
            5_000_000m, 4_900_000m, DateTimeOffset.UtcNow)
        { IsAcknowledged = true });

        // Act
        var response = await _client.GetAsync("/api/risk/breaches/unacknowledged", TestContext.Current.CancellationToken);

        // Assert - the open breach is visible, the acknowledged one is not
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var breaches = await response.Content.ReadFromJsonAsync<List<RiskBreach>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(breaches);
        Assert.Contains(breaches, b => b.BreachId == "breach-101");
        Assert.DoesNotContain(breaches, b => b.BreachId == "breach-102");
    }

    [Fact]
    public async Task GetRiskBreachesByClientEndpoint_ReturnsClientsBreachesOnly()
    {
        // Arrange - breaches for two different clients
        _factory.InMemoryBreachRepository.Add(new RiskBreach(
            "breach-103", "risk-order-15", "risk-client-15", "EURUSD",
            RiskCheckType.MaxOrderSize, RiskSeverity.Warning, "Order exceeds max size",
            100_000m, 250_000m, DateTimeOffset.UtcNow));
        _factory.InMemoryBreachRepository.Add(new RiskBreach(
            "breach-104", "risk-order-16", "risk-client-16", "GBPUSD",
            RiskCheckType.MaxOrderSize, RiskSeverity.Critical, "Order exceeds max size",
            100_000m, 900_000m, DateTimeOffset.UtcNow));

        // Act
        var response = await _client.GetAsync("/api/risk/breaches/client/risk-client-15", TestContext.Current.CancellationToken);

        // Assert - client-scoped: sees its own breach, not the other client's
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var breaches = await response.Content.ReadFromJsonAsync<List<RiskBreach>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(breaches);
        Assert.Contains(breaches, b => b.BreachId == "breach-103");
        Assert.DoesNotContain(breaches, b => b.BreachId == "breach-104");
    }

    [Fact]
    public async Task GetRiskBreachesBySeverityEndpoint_ReturnsSeveritiesBreachesOnly()
    {
        // Arrange - one Critical, one Warning
        _factory.InMemoryBreachRepository.Add(new RiskBreach(
            "breach-105", "risk-order-18", "risk-client-18", "EURUSD",
            RiskCheckType.KillSwitch, RiskSeverity.Critical, "Kill switch tripped",
            0m, 1_000_000m, DateTimeOffset.UtcNow));
        _factory.InMemoryBreachRepository.Add(new RiskBreach(
            "breach-106", "risk-order-19", "risk-client-19", "GBPUSD",
            RiskCheckType.CreditLimit, RiskSeverity.Warning, "Credit utilization high",
            5_000_000m, 4_800_000m, DateTimeOffset.UtcNow));

        // Act
        var criticalResponse = await _client.GetAsync("/api/risk/breaches/severity/Critical", TestContext.Current.CancellationToken);
        var warningResponse = await _client.GetAsync("/api/risk/breaches/severity/Warning", TestContext.Current.CancellationToken);

        // Assert - each query returns only its own severity
        Assert.Equal(HttpStatusCode.OK, criticalResponse.StatusCode);
        var critical = await criticalResponse.Content.ReadFromJsonAsync<List<RiskBreach>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(critical);
        Assert.Contains(critical, b => b.BreachId == "breach-105");
        Assert.DoesNotContain(critical, b => b.BreachId == "breach-106");

        Assert.Equal(HttpStatusCode.OK, warningResponse.StatusCode);
        var warning = await warningResponse.Content.ReadFromJsonAsync<List<RiskBreach>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(warning);
        Assert.Contains(warning, b => b.BreachId == "breach-106");
        Assert.DoesNotContain(warning, b => b.BreachId == "breach-105");
    }

    [Fact]
    public async Task RiskBreachLifecycle_Seed_Query_Acknowledge_ExcludedFromUnacknowledged()
    {
        // Arrange - an open Critical breach
        _factory.InMemoryBreachRepository.Add(new RiskBreach(
            "breach-107", "risk-order-20", "risk-client-20", "EURUSD",
            RiskCheckType.PositionLimit, RiskSeverity.Critical, "Position exceeds limit",
            2_000_000m, 2_750_000m, DateTimeOffset.UtcNow));

        // Act 1 - visible while unacknowledged
        var open = await GetBreachesAsync("/api/risk/breaches/unacknowledged");
        Assert.Contains(open, b => b.BreachId == "breach-107" && !b.IsAcknowledged);

        // Act 2 - acknowledge it
        var response = await _client.PostAsync("/api/risk/breaches/breach-107/acknowledge", null!, TestContext.Current.CancellationToken);

        // Assert 2
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        // Act 3 - no longer unacknowledged, but still returned by the client query as acknowledged
        var after = await GetBreachesAsync("/api/risk/breaches/unacknowledged");
        Assert.DoesNotContain(after, b => b.BreachId == "breach-107");

        var byClient = await GetBreachesAsync("/api/risk/breaches/client/risk-client-20");
        Assert.Contains(byClient, b => b.BreachId == "breach-107" && b.IsAcknowledged);
    }

    [Fact]
    public async Task AcknowledgeRiskBreachEndpoint_AcknowledgesBreach()
    {
        // Arrange
        var breach = new RiskBreach(
            "breach-1",
            "risk-order-13",
            "risk-client-13",
            "EURUSD",
            RiskCheckType.PositionLimit,
            RiskSeverity.Critical,
            "Position exceeds limit",
            1_000_000m,
            1_500_000m,
            DateTimeOffset.UtcNow);
        // Add directly to repo since endpoint doesn't create breaches
        var factory = (RiskApiWebApplicationFactory)_factory;
        factory.InMemoryBreachRepository.Add(breach);

        // Act
        var response = await _client.PostAsync("/api/risk/breaches/breach-1/acknowledge", null!, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        // Verify breach-1 is no longer unacknowledged (membership, not count —
        // other tests may have left their own breaches in the shared repo)
        var getResponse = await _client.GetAsync("/api/risk/breaches/unacknowledged", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var breaches = await getResponse.Content.ReadFromJsonAsync<List<RiskBreach>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(breaches);
        Assert.DoesNotContain(breaches, b => b.BreachId == "breach-1");
    }

    [Fact]
    public async Task AcknowledgeRiskBreachEndpoint_UnknownBreach_ReturnsNotFound()
    {
        // Act
        var response = await _client.PostAsync("/api/risk/breaches/does-not-exist/acknowledge", null!, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---- helpers ----

    private async Task<List<RiskBreach>> GetBreachesAsync(string url)
    {
        var response = await _client.GetAsync(url, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var breaches = await response.Content.ReadFromJsonAsync<List<RiskBreach>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(breaches);
        return breaches;
    }

    private async Task CheckRiskAsync(string orderId, string clientId, string instrumentId, RiskCheckType checkType)
    {
        var dto = new
        {
            OrderId = orderId,
            ClientId = clientId,
            InstrumentId = instrumentId,
            CheckType = checkType.ToString()
        };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");
        await _client.PostAsync("/api/risk/check", content, TestContext.Current.CancellationToken);
    }

    private async Task<RiskLimit> SetRiskLimitAsync(RiskLimit limit)
    {
        var content = new StringContent(JsonSerializer.Serialize(limit), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync("/api/risk/limits", content, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<RiskLimit>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(created);
        return created;
    }
}

/// <summary>
/// Custom WebApplicationFactory that spins up the Risk Minimal API host using the
/// same Program.cs entry point. Risk repositories are replaced with in-memory doubles
/// registered as singletons so data persists across requests. A dummy connection string
/// is supplied so the SQL infrastructure registration doesn't throw before the overrides apply.
/// </summary>
public class RiskApiWebApplicationFactory : WebApplicationFactory<RiskApiProgram::Program>
{
    public InMemoryRiskBreachRepository InMemoryBreachRepository { get; } = new();
    public InMemoryRiskCheckRepository InMemoryCheckRepository { get; } = new();
    public InMemoryRiskLimitRepository InMemoryLimitRepository { get; } = new();

    // Cross-context obligation: accept a shared bridge so the Risk host observes
    // the same repositories and correlation consumer instance as the Analytics host.
    private readonly TcaRiskBreachBridge? _bridge;

    public RiskApiWebApplicationFactory() : this(null)
    {
    }

    internal RiskApiWebApplicationFactory(TcaRiskBreachBridge? bridge)
    {
        _bridge = bridge;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Dummy connection string so the Risk SQL infrastructure registration
        // doesn't throw at host build time; the overrides below are what actually
        // gets used for the requests in these tests.
        builder.UseSetting("ConnectionStrings:BexSql",
            "Server=.;Database=RiskTest;Integrated Security=true;TrustServerCertificate=true;");

        builder.ConfigureTestServices(services =>
        {
            // When a bridge is supplied (cross-context obligation), the Risk host
            // uses the bridge's shared repositories and correlation consumer so that
            // breaches raised through the Analytics host are observed here.
            if (_bridge is not null)
            {
                services.AddSingleton<IRiskBreachRepository>(_bridge.Breaches);
                services.AddSingleton<IRiskCheckRepository>(InMemoryCheckRepository);
                services.AddSingleton<IRiskLimitRepository>(_bridge.Limits);
                services.AddSingleton<IRiskExecutionCorrelationConsumer>(_bridge.CorrelationConsumer);
                return;
            }

            // Otherwise (ordinary endpoint tests) private singleton repos are used so
            // the in-memory data persists across the multiple HTTP requests within one
            // test (POST → GET).
            services.AddSingleton<IRiskBreachRepository>(InMemoryBreachRepository);
            services.AddSingleton<IRiskCheckRepository>(InMemoryCheckRepository);
            services.AddSingleton<IRiskLimitRepository>(InMemoryLimitRepository);
            services.AddScoped<IRiskExecutionCorrelationConsumer>(sp => new BEX.Risk.Infrastructure.Correlation.InMemoryRiskExecutionCorrelationConsumer(
                sp.GetRequiredService<IRiskLimitRepository>(),
                sp.GetRequiredService<IRiskBreachRepository>()));
        });
    }
}

