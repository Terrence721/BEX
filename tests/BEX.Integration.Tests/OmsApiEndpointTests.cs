// cspell:ignore EURUSD GBPUSD AAPL

extern alias OmsApiProgram;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BEX.OMS.Domain;
using BEX.Integration.Tests.InMemory;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace BEX.Integration.Tests;

/// <summary>
/// End-to-end integration tests for the OMS API endpoints.
/// Spins up the actual Minimal API host and tests HTTP request/response round-trips.
/// No Cloud SQL dependency — order and execution report repositories are replaced
/// with in-memory doubles registered as singletons so data persists across requests.
/// </summary>
public class OmsApiEndpointTests : IClassFixture<OmsApiWebApplicationFactory>
{
    private readonly OmsApiWebApplicationFactory _factory;
    private readonly HttpClient _client;

    // ASP.NET serializes enums as strings ("Buy"/"New") and JSON in camelCase
    // (clientId, orderId, etc.), so client-side deserialization must be
    // case-insensitive and understand string enums.
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public OmsApiEndpointTests(OmsApiWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task OnboardClientEndpoint_ReturnsCreatedClient()
    {
        // Arrange
        var dto = new
        {
            ClientId = "oms-client-1",
            Name = "Acme Treasury",
            Type = "Corporate",
            CountryCode = "US",
            TaxId = "US-TAX-1"
        };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/oms/clients", content, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var client = await response.Content.ReadFromJsonAsync<Client>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(client);
        Assert.Equal("oms-client-1", client.ClientId);
        Assert.Equal("Acme Treasury", client.Name);
        Assert.Equal(ClientType.Corporate, client.Type);
        Assert.Equal("US", client.CountryCode);
        Assert.Equal("US-TAX-1", client.TaxId);
        Assert.True(client.IsActive);
    }

    [Fact]
    public async Task OnboardClientEndpoint_DuplicateId_ReturnsBadRequest()
    {
        // Arrange - onboard a client id unique to this shared fixture
        await OnboardClientAsync("oms-client-dup", "Dup Corp", ClientType.Corporate, "US", "US-TAX-D");

        // Act - re-onboard the same id
        var dto = new
        {
            ClientId = "oms-client-dup",
            Name = "Dup Corp",
            Type = "Corporate",
            CountryCode = "US",
            TaxId = "US-TAX-D"
        };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync("/api/oms/clients", content, TestContext.Current.CancellationToken);

        // Assert - the domain duplicate failure surfaces as 400 with the error body
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<Dictionary<string, string?>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(error);
        Assert.Contains("oms-client-dup", error["error"]);
    }

    [Fact]
    public async Task GetClientEndpoint_ReturnsClient()
    {
        // Arrange - onboard a client first
        await OnboardClientAsync("oms-client-2", "Beta Corp", ClientType.Institutional, "GB", "GB-TAX-2");

        // Act
        var response = await _client.GetAsync("/api/oms/clients/oms-client-2", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var client = await response.Content.ReadFromJsonAsync<Client>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(client);
        Assert.Equal("oms-client-2", client.ClientId);
        Assert.Equal("Beta Corp", client.Name);
        Assert.Equal(ClientType.Institutional, client.Type);
    }

    [Fact]
    public async Task GetClientEndpoint_UnknownClient_ReturnsNotFound()
    {
        // Act
        var response = await _client.GetAsync("/api/oms/clients/does-not-exist", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdateClientEndpoint_UpdatesProvidedFieldsOnly()
    {
        // Arrange
        await OnboardClientAsync("oms-client-3", "Gamma LLC", ClientType.Retail, "CA", "CA-TAX-3");

        var dto = new { Name = "Gamma Corporation", Type = "Institutional" };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PutAsync("/api/oms/clients/oms-client-3", content, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var client = await response.Content.ReadFromJsonAsync<Client>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(client);
        Assert.Equal("Gamma Corporation", client.Name);
        Assert.Equal(ClientType.Institutional, client.Type);
        Assert.Equal("CA", client.CountryCode);   // unchanged
        Assert.Equal("CA-TAX-3", client.TaxId);   // unchanged
        Assert.True(client.IsActive);             // unchanged
    }

    [Fact]
    public async Task UpdateClientEndpoint_UnknownClient_ReturnsNotFound()
    {
        // Arrange
        var dto = new { Name = "Nope" };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PutAsync("/api/oms/clients/does-not-exist", content, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetClientsByTypeEndpoint_ReturnsMatchingClients()
    {
        // Arrange
        await OnboardClientAsync("oms-c-inst", "Institutional Desk", ClientType.Institutional);
        await OnboardClientAsync("oms-c-corp", "Corporate Treasury", ClientType.Corporate);
        await OnboardClientAsync("oms-c-retail", "Retail Trader", ClientType.Retail);

        // Act
        var response = await _client.GetAsync("/api/oms/clients?type=Institutional", TestContext.Current.CancellationToken);

        // Assert. Because the client repository is a singleton shared across all
        // tests in the class, earlier tests may have onboarded additional
        // Institutional clients; assert that every returned client is Institutional
        // and that this test's own client is present, rather than expecting a count.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var clients = await response.Content.ReadFromJsonAsync<List<Client>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(clients);
        Assert.NotEmpty(clients);
        Assert.All(clients, c => Assert.Equal(ClientType.Institutional, c.Type));
        Assert.Contains(clients, c => c.ClientId == "oms-c-inst");
    }

    [Fact]
    public async Task SubmitOrderEndpoint_ReturnsExecutionReport()
    {
        // Arrange - client must exist for the order (business rule, though the endpoint
        // itself doesn't validate client existence at the HTTP layer)
        await OnboardClientAsync("oms-client-4", "Delta Fund", ClientType.Institutional);

        var dto = new
        {
            OrderId = "oms-order-1",
            ClientId = "oms-client-4",
            InstrumentId = "EURUSD",
            Side = "Buy",
            Qty = 1_000_000m,
            Type = "Market"
        };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/oms/orders", content, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var report = await response.Content.ReadFromJsonAsync<ExecutionReport>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(report);
        Assert.Equal("oms-order-1", report.OrderId);
        Assert.Equal("oms-client-4", report.ClientId);
        Assert.Equal("EURUSD", report.InstrumentId);
        Assert.Equal(OrderSide.Buy, report.Side);
        Assert.Equal(OrderStatus.New, report.Status);
        Assert.Equal(1_000_000m, report.Qty);
        Assert.Equal(1_000_000m, report.LeavesQty);
        Assert.Equal(0m, report.CumQty);
    }

    [Fact]
    public async Task SubmitOrderEndpoint_DuplicateOrderId_IsIdempotent_ReturnsExistingReport()
    {
        // Arrange
        await OnboardClientAsync("oms-client-14", "Eps Fund", ClientType.Institutional);
        await SubmitOrderAsync("oms-order-12", "oms-client-14", "EURUSD", OrderSide.Buy, 150_000m);
        var firstResponse = await _client.GetAsync("/api/oms/orders/oms-order-12/executions/latest", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        var first = await firstResponse.Content.ReadFromJsonAsync<ExecutionReport>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(first);

        // Act - re-submit the same order id (at-least-once delivery)
        var dto = new
        {
            OrderId = "oms-order-12",
            ClientId = "oms-client-14",
            InstrumentId = "EURUSD",
            Side = "Buy",
            Qty = 150_000m,
            Type = "Market"
        };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync("/api/oms/orders", content, TestContext.Current.CancellationToken);

        // Assert - the duplicate is deduped: 200 with the existing execution report,
        // and the executions history still holds exactly one report for the order.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var report = await response.Content.ReadFromJsonAsync<ExecutionReport>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(report);
        Assert.Equal(first, report);

        var execResponse = await _client.GetAsync("/api/oms/orders/oms-order-12/executions", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, execResponse.StatusCode);
        var executions = await execResponse.Content.ReadFromJsonAsync<IEnumerable<ExecutionReport>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(executions);
        Assert.Single(executions);
    }

    [Fact]
    public async Task GetOrderEndpoint_ReturnsOrder()
    {
        // Arrange
        await SubmitOrderAsync("oms-order-2", "oms-client-5", "GBPUSD", OrderSide.Sell, 500_000m);

        // Act
        var response = await _client.GetAsync("/api/oms/orders/oms-order-2", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = await response.Content.ReadFromJsonAsync<Order>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(order);
        Assert.Equal("oms-order-2", order.OrderId);
        Assert.Equal("oms-client-5", order.ClientId);
        Assert.Equal("GBPUSD", order.InstrumentId);
        Assert.Equal(OrderSide.Sell, order.Side);
        Assert.Equal(OrderStatus.New, order.Status);
    }

    [Fact]
    public async Task GetOrderEndpoint_UnknownOrder_ReturnsNotFound()
    {
        // Act
        var response = await _client.GetAsync("/api/oms/orders/does-not-exist", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetOrdersByClientEndpoint_ReturnsClientOrders()
    {
        // Arrange
        await SubmitOrderAsync("oms-order-3", "oms-client-6", "AAPL", OrderSide.Buy, 10_000m);
        await SubmitOrderAsync("oms-order-4", "oms-client-6", "AAPL", OrderSide.Sell, 20_000m);
        await SubmitOrderAsync("oms-order-5", "oms-client-7", "EURUSD", OrderSide.Buy, 30_000m);

        // Act
        var response = await _client.GetAsync("/api/oms/clients/oms-client-6/orders", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var orders = await response.Content.ReadFromJsonAsync<List<Order>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(orders);
        Assert.Equal(2, orders.Count);
        Assert.All(orders, o => Assert.Equal("oms-client-6", o.ClientId));
    }

    [Fact]
    public async Task GetOpenOrdersByClientEndpoint_ReturnsOnlyOpenOrders()
    {
        // Arrange
        await SubmitOrderAsync("oms-order-6", "oms-client-8", "EURUSD", OrderSide.Buy, 100_000m);
        await CancelOrderAsync("oms-order-6");

        // Act
        var response = await _client.GetAsync("/api/oms/clients/oms-client-8/orders/open", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var orders = await response.Content.ReadFromJsonAsync<List<Order>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(orders);
        Assert.Empty(orders);
    }

    [Fact]
    public async Task CancelOrderEndpoint_CancelsOrder()
    {
        // Arrange
        await SubmitOrderAsync("oms-order-7", "oms-client-9", "GBPUSD", OrderSide.Sell, 75_000m);

        // Act
        var response = await _client.PostAsync("/api/oms/orders/oms-order-7/cancel", null!, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var report = await response.Content.ReadFromJsonAsync<ExecutionReport>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(report);
        Assert.Equal(OrderStatus.Cancelled, report.Status);
        Assert.Equal("Cancelled by client", report.RejectReason);
    }

    [Fact]
    public async Task CancelOrderEndpoint_TerminalStatus_ReturnsBadRequest()
    {
        // Arrange
        await SubmitOrderAsync("oms-order-8", "oms-client-10", "EURUSD", OrderSide.Buy, 50_000m);
        await CancelOrderAsync("oms-order-8");

        // Act - cancelling an already-cancelled order should fail
        var response = await _client.PostAsync("/api/oms/orders/oms-order-8/cancel", null!, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CancelOrderEndpoint_UnknownOrder_ReturnsBadRequest()
    {
        // Act
        var response = await _client.PostAsync("/api/oms/orders/does-not-exist/cancel", null!, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<Dictionary<string, string?>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(error);
        Assert.Contains("does-not-exist", error["error"]);
    }

    [Fact]
    public async Task ReplaceOrderEndpoint_UnknownOrder_ReturnsBadRequest()
    {
        // Arrange
        var dto = new { NewQty = 10_000m };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/oms/orders/does-not-exist/replace", content, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ReplaceOrderEndpoint_TerminalStatus_ReturnsBadRequest()
    {
        // Arrange - cancel first to push the order into a terminal status
        await SubmitOrderAsync("oms-order-13", "oms-client-10", "EURUSD", OrderSide.Sell, 50_000m);
        await CancelOrderAsync("oms-order-13");

        // Act
        var dto = new { NewQty = 25_000m };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync("/api/oms/orders/oms-order-13/replace", content, TestContext.Current.CancellationToken);

        // Assert - a replaced order cannot be re-replaced
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ReplaceOrderEndpoint_ReplacesOrder()
    {
        // Arrange
        await SubmitOrderAsync("oms-order-9", "oms-client-11", "AAPL", OrderSide.Buy, 10_000m, limitPrice: 190.00m);

        var dto = new { NewQty = 25_000m, NewLimitPrice = 195.00m };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/oms/orders/oms-order-9/replace", content, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var report = await response.Content.ReadFromJsonAsync<ExecutionReport>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(report);
        Assert.Equal(OrderStatus.PendingReplace, report.Status);
        Assert.Equal(25_000m, report.Qty);
        Assert.Equal(195.00m, report.LimitPrice);
    }

    [Fact]
    public async Task GetExecutionReportsEndpoint_ReturnsReportsForOrder()
    {
        // Arrange
        await SubmitOrderAsync("oms-order-10", "oms-client-12", "EURUSD", OrderSide.Buy, 200_000m);
        await CancelOrderAsync("oms-order-10");

        // Act
        var response = await _client.GetAsync("/api/oms/orders/oms-order-10/executions", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var reports = await response.Content.ReadFromJsonAsync<List<ExecutionReport>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(reports);
        Assert.Equal(2, reports.Count);
        Assert.Equal(OrderStatus.New, reports[0].Status);
        Assert.Equal(OrderStatus.Cancelled, reports[1].Status);
    }

    [Fact]
    public async Task GetLatestExecutionReportEndpoint_ReturnsLatestReport()
    {
        // Arrange
        await SubmitOrderAsync("oms-order-11", "oms-client-13", "GBPUSD", OrderSide.Sell, 300_000m);
        await CancelOrderAsync("oms-order-11");

        // Act
        var response = await _client.GetAsync("/api/oms/orders/oms-order-11/executions/latest", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var report = await response.Content.ReadFromJsonAsync<ExecutionReport>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(report);
        Assert.Equal(OrderStatus.Cancelled, report.Status);
    }

    [Fact]
    public async Task GetLatestExecutionReportEndpoint_UnknownOrder_ReturnsNotFound()
    {
        // Act
        var response = await _client.GetAsync("/api/oms/orders/does-not-exist/executions/latest", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task OrderLifecycle_Submit_Replace_Cancel_ProducesOrderedReportStream()
    {
        // Arrange - submit a limit order
        var submitResponse = await SubmitOrderAsync(
            "oms-order-14", "oms-client-15", "GBPUSD", OrderSide.Buy, 40_000m, limitPrice: 130.00m);
        var submitReport = await submitResponse.Content.ReadFromJsonAsync<ExecutionReport>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(submitReport);
        Assert.Equal(OrderStatus.New, submitReport.Status);

        // Act - replace it, then cancel it
        var dto = new { NewQty = 60_000m, NewLimitPrice = 131.50m };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");
        var replaceResponse = await _client.PostAsync("/api/oms/orders/oms-order-14/replace", content, TestContext.Current.CancellationToken);
        var replaceReport = await replaceResponse.Content.ReadFromJsonAsync<ExecutionReport>(_jsonOptions, TestContext.Current.CancellationToken);

        var cancelResponse = await _client.PostAsync("/api/oms/orders/oms-order-14/cancel", null!, TestContext.Current.CancellationToken);
        var cancelReport = await cancelResponse.Content.ReadFromJsonAsync<ExecutionReport>(_jsonOptions, TestContext.Current.CancellationToken);

        // Assert - the report stream records the full lifecycle in order
        Assert.Equal(HttpStatusCode.OK, replaceResponse.StatusCode);
        Assert.NotNull(replaceReport);
        Assert.Equal(OrderStatus.PendingReplace, replaceReport.Status);
        Assert.Equal(60_000m, replaceReport.Qty);
        Assert.Equal(131.50m, replaceReport.LimitPrice);

        Assert.Equal(HttpStatusCode.OK, cancelResponse.StatusCode);
        Assert.NotNull(cancelReport);
        Assert.Equal(OrderStatus.Cancelled, cancelReport.Status);

        var executionsResponse = await _client.GetAsync("/api/oms/orders/oms-order-14/executions", TestContext.Current.CancellationToken);
        var reports = await executionsResponse.Content.ReadFromJsonAsync<List<ExecutionReport>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(reports);
        Assert.Equal(3, reports.Count);
        Assert.Equal(OrderStatus.New, reports[0].Status);
        Assert.Equal(OrderStatus.PendingReplace, reports[1].Status);
        Assert.Equal(OrderStatus.Cancelled, reports[2].Status);

        // The order itself reflects the terminal cancel
        var orderResponse = await _client.GetAsync("/api/oms/orders/oms-order-14", TestContext.Current.CancellationToken);
        var order = await orderResponse.Content.ReadFromJsonAsync<Order>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(order);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal(60_000m, order.Qty);
        Assert.Equal(131.50m, order.LimitPrice);
    }

    // ---- helpers ----

    private async Task OnboardClientAsync(string clientId, string name, ClientType type, string? countryCode = null, string? taxId = null)
    {
        var dto = new { ClientId = clientId, Name = name, Type = type.ToString(), CountryCode = countryCode, TaxId = taxId };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");
        await _client.PostAsync("/api/oms/clients", content, TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> SubmitOrderAsync(string orderId, string clientId, string instrumentId, OrderSide side, decimal qty,
        OrderType type = OrderType.Market, decimal? limitPrice = null, TimeInForce timeInForce = TimeInForce.Day)
    {
        var dto = new
        {
            OrderId = orderId,
            ClientId = clientId,
            InstrumentId = instrumentId,
            Side = side.ToString(),
            Qty = qty,
            Type = type.ToString(),
            LimitPrice = limitPrice,
            TimeInForce = timeInForce.ToString()
        };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");
        return await _client.PostAsync("/api/oms/orders", content, TestContext.Current.CancellationToken);
    }

    private async Task CancelOrderAsync(string orderId)
    {
        await _client.PostAsync($"/api/oms/orders/{orderId}/cancel", null!, TestContext.Current.CancellationToken);
    }
}

/// <summary>
/// Custom WebApplicationFactory that spins up the OMS Minimal API host using the
/// same Program.cs entry point. Order and execution report repositories are
/// replaced with in-memory doubles registered as singletons so data persists
/// across POST→GET within a test. A dummy connection string is supplied so the
/// SQL infrastructure registration doesn't throw before the overrides apply.
/// </summary>
public class OmsApiWebApplicationFactory : WebApplicationFactory<OmsApiProgram::Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Dummy connection string so the OMS SQL infrastructure registration
        // doesn't throw at host build time; the overrides below are what actually
        // gets used for the requests in these tests.
        builder.UseSetting("ConnectionStrings:BexSql",
            "Server=.;Database=OmsTest;Integrated Security=true;TrustServerCertificate=true;");

        builder.ConfigureTestServices(services =>
        {
            // Singleton so the in-memory data persists across the multiple
            // HTTP requests within one test (POST → GET).
            services.AddSingleton<IClientRepository>(new InMemoryClientRepository());
            services.AddSingleton<IOrderRepository>(new InMemoryOrderRepository());
            services.AddSingleton<IExecutionReportRepository>(new InMemoryExecutionReportRepository());
        });
    }
}
