extern alias SettlementApiProgram;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BEX.Settlement.Domain;
using BEX.Settlement.Infrastructure;
using BEX.Settlement.Infrastructure.Publishers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace BEX.Integration.Tests;

/// <summary>
/// End-to-end integration tests for the Settlement API endpoints.
/// Spins up the actual Minimal API host and tests HTTP request/response round-trips.
/// No Cloud SQL dependency — the settlement store and event publisher are replaced
/// with in-memory doubles registered as singletons so data persists across requests.
/// </summary>
public class SettlementApiEndpointTests : IClassFixture<SettlementApiWebApplicationFactory>
{
    private readonly SettlementApiWebApplicationFactory _factory;
    private readonly HttpClient _client;

    // ASP.NET serializes enums as strings ("Pending"/"Cls") and JSON in camelCase
    // (settlementId, tradeId, etc.), so client-side deserialization must be
    // case-insensitive and understand string enums.
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public SettlementApiEndpointTests(SettlementApiWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CreateInstructionEndpoint_CreatesPendingInstruction()
    {
        // Arrange
        // cspell:ignore EURUSD
        var dto = new
        {
            TradeId = "sett-trade-1",
            OrderId = "sett-order-1",
            ClientId = "sett-client-1",
            InstrumentId = "EURUSD",
            Side = "Buy",
            ExecPrice = 1.0850m,
            ExecQty = 1_000_000m,
            Counterparty = "CLS-BANK-A",
            SsiReference = "SSI-001",
            Method = "Cls"
        };

        // Act
        var response = await _client.PostAsync("/api/settlement/instructions",
            new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var instruction = await response.Content.ReadFromJsonAsync<SettlementInstruction>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(instruction);
        Assert.NotEmpty(instruction.SettlementId);
        Assert.Equal("sett-trade-1", instruction.TradeId);
        Assert.Equal("sett-client-1", instruction.ClientId);
        Assert.Equal(SettlementMethod.Cls, instruction.Method);
        Assert.Equal(SettlementStatus.Pending, instruction.Status);
        Assert.Equal(1_085_000m, instruction.Notional); // execPrice × execQty
        Assert.Equal(SettlementCalendar.SpotSettlementDate(instruction.TradeDateUtc), instruction.SettlementDateUtc); // T+2 default
        Assert.False(instruction.IsFinal);
        Assert.Null(instruction.ConfirmedAtUtc);
        Assert.Null(instruction.SettledAtUtc);
    }

    [Fact]
    public async Task CreateInstructionEndpoint_WithExplicitSettlementDate_IsPreserved()
    {
        // Arrange - an explicit T+30 forward date instead of the T+2 spot default
        var explicitDate = new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
        var dto = new
        {
            TradeId = "sett-trade-2",
            OrderId = "sett-order-2",
            ClientId = "sett-client-2",
            InstrumentId = "EURUSD",
            Side = "Sell",
            ExecPrice = 1.09m,
            ExecQty = 500_000m,
            Counterparty = "CORR-BANK-B",
            SsiReference = "SSI-002",
            Method = "Correspondent",
            SettlementDateUtc = explicitDate
        };

        // Act
        var response = await _client.PostAsync("/api/settlement/instructions",
            new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var instruction = await response.Content.ReadFromJsonAsync<SettlementInstruction>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(instruction);
        Assert.Equal(explicitDate, instruction.SettlementDateUtc);
        Assert.Equal(SettlementMethod.Correspondent, instruction.Method);
    }

    [Fact]
    public async Task GetInstructionEndpoint_ReturnsInstruction()
    {
        // Arrange
        var created = await CreateInstructionAsync("sett-trade-3", "sett-client-3");

        // Act
        var response = await _client.GetAsync($"/api/settlement/instructions/{created.SettlementId}", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var instruction = await response.Content.ReadFromJsonAsync<SettlementInstruction>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(instruction);
        Assert.Equal(created.SettlementId, instruction.SettlementId);
        Assert.Equal("sett-trade-3", instruction.TradeId);
        Assert.Equal(SettlementMethod.Bilateral, instruction.Method);
        Assert.Equal(SettlementStatus.Pending, instruction.Status);
    }

    [Fact]
    public async Task GetInstructionEndpoint_Unknown_ReturnsNotFound()
    {
        // Act
        var response = await _client.GetAsync("/api/settlement/instructions/does-not-exist", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetInstructionsByClientEndpoint_ReturnsClientsInstructionsOnly()
    {
        // Arrange - two clients, one instruction each
        var forClientA = await CreateInstructionAsync("sett-trade-4", "sett-client-4");
        await CreateInstructionAsync("sett-trade-5", "sett-client-5");

        // Act
        var response = await _client.GetAsync("/api/settlement/instructions/client/sett-client-4", TestContext.Current.CancellationToken);

        // Assert - client-scoped: sees its own instruction, not the other client's
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var instructions = await response.Content.ReadFromJsonAsync<List<SettlementInstruction>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(instructions);
        Assert.Contains(instructions, i => i.SettlementId == forClientA.SettlementId);
        Assert.DoesNotContain(instructions, i => i.ClientId == "sett-client-5");
    }

    [Fact]
    public async Task GetInstructionsByTradeEndpoint_ReturnsTradesInstructionsOnly()
    {
        // Arrange - two different trades for one client
        await CreateInstructionAsync("sett-trade-6", "sett-client-6");
        await CreateInstructionAsync("sett-trade-7", "sett-client-6");

        // Act
        var response = await _client.GetAsync("/api/settlement/instructions/trade/sett-trade-6", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var instructions = await response.Content.ReadFromJsonAsync<List<SettlementInstruction>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(instructions);
        Assert.Contains(instructions, i => i.TradeId == "sett-trade-6");
        Assert.DoesNotContain(instructions, i => i.TradeId == "sett-trade-7");
    }

    [Fact]
    public async Task GetInstructionsByStatusEndpoint_ReturnsStatusesInstructions()
    {
        // Arrange - one confirmed, one still pending
        var toConfirm = await CreateInstructionAsync("sett-trade-8", "sett-client-8");
        await ConfirmAsync(toConfirm.SettlementId);

        // Act
        var confirmedResponse = await _client.GetAsync("/api/settlement/instructions/status/Confirmed", TestContext.Current.CancellationToken);
        var pendingResponse = await _client.GetAsync("/api/settlement/instructions/status/Pending", TestContext.Current.CancellationToken);

        // Assert - each query returns only its own status
        Assert.Equal(HttpStatusCode.OK, confirmedResponse.StatusCode);
        var confirmed = await confirmedResponse.Content.ReadFromJsonAsync<List<SettlementInstruction>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(confirmed);
        Assert.Contains(confirmed, i => i.SettlementId == toConfirm.SettlementId && i.Status == SettlementStatus.Confirmed);

        Assert.Equal(HttpStatusCode.OK, pendingResponse.StatusCode);
        var pending = await pendingResponse.Content.ReadFromJsonAsync<List<SettlementInstruction>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(pending);
        Assert.DoesNotContain(pending, i => i.SettlementId == toConfirm.SettlementId);
    }

    [Fact]
    public async Task GetPendingEndpoint_ReturnsOpenInstructionsExcludesFinal()
    {
        // Arrange - pending + confirmed are open; settled + failed are final
        var openPending = await CreateInstructionAsync("sett-trade-9", "sett-client-9");
        var openConfirmed = await CreateInstructionAsync("sett-trade-10", "sett-client-9");
        await ConfirmAsync(openConfirmed.SettlementId);
        var failed = await CreateInstructionAsync("sett-trade-11", "sett-client-9");
        await FailAsync(failed.SettlementId, "SSI mismatch");

        // Act
        var response = await _client.GetAsync("/api/settlement/instructions/pending", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var open = await response.Content.ReadFromJsonAsync<List<SettlementInstruction>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(open);
        Assert.Contains(open, i => i.SettlementId == openPending.SettlementId);
        Assert.Contains(open, i => i.SettlementId == openConfirmed.SettlementId);
        Assert.DoesNotContain(open, i => i.SettlementId == failed.SettlementId);
    }

    [Fact]
    public async Task ConfirmEndpoint_ConfirmsPendingInstruction()
    {
        // Arrange
        var created = await CreateInstructionAsync("sett-trade-12", "sett-client-12");

        // Act
        await ConfirmAsync(created.SettlementId);

        // Assert
        var response = await _client.GetAsync($"/api/settlement/instructions/{created.SettlementId}", TestContext.Current.CancellationToken);
        var instruction = await response.Content.ReadFromJsonAsync<SettlementInstruction>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(instruction);
        Assert.Equal(SettlementStatus.Confirmed, instruction.Status);
        Assert.NotNull(instruction.ConfirmedAtUtc);
        Assert.Null(instruction.SettledAtUtc);
    }

    [Fact]
    public async Task ConfirmEndpoint_UnknownOrAlreadyConfirmed_ReturnsNotFound()
    {
        // Arrange - confirm is one-shot: Pending → Confirmed only
        var created = await CreateInstructionAsync("sett-trade-13", "sett-client-13");
        await ConfirmAsync(created.SettlementId);

        // Act
        var unknownResponse = await _client.PostAsync("/api/settlement/instructions/does-not-exist/confirm", null!, TestContext.Current.CancellationToken);
        var alreadyConfirmedResponse = await _client.PostAsync($"/api/settlement/instructions/{created.SettlementId}/confirm", null!, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, unknownResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, alreadyConfirmedResponse.StatusCode);
    }

    [Fact]
    public async Task Lifecycle_Create_Confirm_Settle_PublishesSettledEvent()
    {
        // Arrange
        var created = await CreateInstructionAsync("sett-trade-14", "sett-client-14");

        // Settle before confirm is rejected (must go Pending → Confirmed first)
        var tooEarly = await _client.PostAsync($"/api/settlement/instructions/{created.SettlementId}/settle", null!, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, tooEarly.StatusCode);

        // Act - confirm, then settle
        await ConfirmAsync(created.SettlementId);
        var settleResponse = await _client.PostAsync($"/api/settlement/instructions/{created.SettlementId}/settle", null!, TestContext.Current.CancellationToken);

        // Assert 1 - settled in place
        Assert.Equal(HttpStatusCode.NoContent, settleResponse.StatusCode);
        var getResponse = await _client.GetAsync($"/api/settlement/instructions/{created.SettlementId}", TestContext.Current.CancellationToken);
        var settled = await getResponse.Content.ReadFromJsonAsync<SettlementInstruction>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(settled);
        Assert.Equal(SettlementStatus.Settled, settled.Status);
        Assert.NotNull(settled.SettledAtUtc);
        Assert.True(settled.IsFinal);

        // Assert 2 - a trade.settled event was published for the terminal state
        var events = _factory.InMemoryEventPublisher.Published;
        var published = Assert.Single(events, e => e.SettlementId == created.SettlementId);
        Assert.Equal("Settled", published.Status);
        Assert.Equal("sett-trade-14", published.TradeId);
        Assert.Equal(1_085_000m, published.Notional);
        Assert.Null(published.FailureReason);

        // Settled is terminal — settling again is rejected
        var again = await _client.PostAsync($"/api/settlement/instructions/{created.SettlementId}/settle", null!, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Single(events, e => e.SettlementId == created.SettlementId);
    }

    [Fact]
    public async Task FailEndpoint_FailsPendingInstruction_PublishesFailureEvent()
    {
        // Arrange
        var created = await CreateInstructionAsync("sett-trade-15", "sett-client-15");

        // Act
        // cspell:ignore nostro
        var failResponse = await _client.PostAsync($"/api/settlement/instructions/{created.SettlementId}/fail",
            new StringContent(JsonSerializer.Serialize(new { Reason = "Insufficient nostro balance" }), Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        // Assert 1 - failed in place, with the reason
        Assert.Equal(HttpStatusCode.NoContent, failResponse.StatusCode);
        var getResponse = await _client.GetAsync($"/api/settlement/instructions/{created.SettlementId}", TestContext.Current.CancellationToken);
        var failed = await getResponse.Content.ReadFromJsonAsync<SettlementInstruction>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(failed);
        Assert.Equal(SettlementStatus.Failed, failed.Status);
        Assert.Equal("Insufficient nostro balance", failed.FailureReason);
        Assert.True(failed.IsFinal);

        // Assert 2 - the terminal-state event carried the failure reason
        var published = Assert.Single(_factory.InMemoryEventPublisher.Published, e => e.SettlementId == created.SettlementId);
        Assert.Equal("Failed", published.Status);
        Assert.Equal("Insufficient nostro balance", published.FailureReason);
        Assert.Null(published.SettledAtUtc);

        // Failed is terminal — confirm/settle/fail-again are all rejected
        Assert.Equal(HttpStatusCode.NotFound,
            (await _client.PostAsync($"/api/settlement/instructions/{created.SettlementId}/confirm", null!, TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _client.PostAsync($"/api/settlement/instructions/{created.SettlementId}/settle", null!, TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _client.PostAsync($"/api/settlement/instructions/{created.SettlementId}/fail",
                new StringContent(JsonSerializer.Serialize(new { Reason = "again" }), Encoding.UTF8, "application/json"),
                TestContext.Current.CancellationToken)).StatusCode);
    }

    // ---- helpers ----

    private async Task<SettlementInstruction> CreateInstructionAsync(string tradeId, string clientId,
        string method = "Bilateral")
    {
        var dto = new
        {
            TradeId = tradeId,
            OrderId = $"sett-order-{tradeId}",
            ClientId = clientId,
            InstrumentId = "EURUSD",
            Side = "Buy",
            ExecPrice = 1.0850m,
            ExecQty = 1_000_000m,
            Counterparty = "CLS-BANK-A",
            SsiReference = "SSI-100",
            Method = method
        };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync("/api/settlement/instructions", content, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<SettlementInstruction>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(created);
        return created;
    }

    private async Task ConfirmAsync(string settlementId)
    {
        var response = await _client.PostAsync($"/api/settlement/instructions/{settlementId}/confirm", null!, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task FailAsync(string settlementId, string reason)
    {
        var content = new StringContent(JsonSerializer.Serialize(new { Reason = reason }), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync($"/api/settlement/instructions/{settlementId}/fail", content, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }
}

/// <summary>
/// Custom WebApplicationFactory that spins up the Settlement Minimal API host using the
/// same Program.cs entry point. The settlement store and event publisher are replaced
/// with in-memory doubles registered as singletons so data (and published events)
/// persist across the multiple HTTP requests within one test.
/// </summary>
public class SettlementApiWebApplicationFactory : WebApplicationFactory<SettlementApiProgram::Program>
{
    public InMemorySettlementRepository InMemorySettlementRepository { get; } = new();
    public InMemorySettlementEventPublisher InMemoryEventPublisher { get; } = new();

    // The hold gate can be injected so a cross-context interaction test shares one
    // gate instance between the Compliance and Settlement hosts; without one a
    // private gate is used, leaving the existing endpoint tests unaffected.
    // xUnit resolves the class fixture via the parameterless constructor, so the
    // injectable form is a separate internal constructor.
    private readonly ISettlementHoldGate _holdGate;

    public SettlementApiWebApplicationFactory()
    {
        _holdGate = new InMemorySettlementHoldGate();
    }

    internal SettlementApiWebApplicationFactory(ISettlementHoldGate holdGate)
    {
        _holdGate = holdGate;
    }

    public ISettlementHoldGate InMemoryHoldGate => _holdGate;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            // Singleton so the in-memory data persists across the multiple
            // HTTP requests within one test (POST → GET → confirm → settle).
            services.AddSingleton<ISettlementRepository>(InMemorySettlementRepository);
            services.AddSingleton<ISettlementEventPublisher>(InMemoryEventPublisher);

            // Singleton hold gate. In the cross-context obligation the Compliance
            // bridge marks a client held when a Critical alert is recorded and
            // releases it on acknowledgment; the Settlement service consults this
            // same gate instance, so a held client's transitions are rejected.
            services.AddSingleton<ISettlementHoldGate>(_holdGate);
        });
    }
}
