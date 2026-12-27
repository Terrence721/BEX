// cspell:ignore EURUSD GBPUSD AAPL TSLA MSFT

extern alias PricingApiProgram;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BEX.Pricing.Domain;
using BEX.Integration.Tests.InMemory;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace BEX.Integration.Tests;

/// <summary>
/// End-to-end integration tests for the Pricing API endpoints.
/// Spins up the actual Minimal API host and tests HTTP request/response round-trips.
/// No Cloud SQL dependency — the pricing quote repository is replaced with an
/// in-memory double registered as a singleton so data persists across requests.
/// Each test uses unique instrument IDs to avoid cross-test data collisions
/// since the in-memory repository is a singleton shared across all tests.
/// </summary>
public class PricingApiEndpointTests : IClassFixture<PricingApiWebApplicationFactory>
{
    private readonly PricingApiWebApplicationFactory _factory;
    private readonly HttpClient _client;

    // cspell:ignore Scholes
    // ASP.NET serializes enums as strings ("Market"/"BlackScholes") and JSON in camelCase
    // (instrumentId, spotPrice, etc.), so client-side deserialization must be
    // case-insensitive and understand string enums.
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public PricingApiEndpointTests(PricingApiWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task ComputeQuoteEndpoint_ReturnsQuote()
    {
        // Arrange
        var dto = new
        {
            InstrumentId = "PRICING_QUOTE1",
            SpotPrice = 1050.00m,
            StrikePrice = 1040.00m,
            Volatility = 0.20m,
            RiskFreeRate = 0.05m,
            TimeToExpiry = 0.5m,
            Model = "Market"
        };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/pricing/quote", content, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var quote = await response.Content.ReadFromJsonAsync<PricingQuote>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(quote);
        Assert.Equal("PRICING_QUOTE1", quote.InstrumentId);
        Assert.Equal(PricingModel.Market, quote.Model);
        // MVP market quote: mid = spot, bid = spot * 0.999, ask = spot * 1.001
        Assert.Equal(1050.00m, quote.MidPrice);
        Assert.Equal(1048.95m, quote.BidPrice);   // 1050 * 0.999
        Assert.Equal(1051.05m, quote.AskPrice);   // 1050 * 1.001
        Assert.NotEqual(Guid.Empty.ToString("N"), quote.QuoteId);
    }

    [Fact]
    public async Task ComputeQuoteEndpoint_InvalidParameters_ReturnsBadRequest()
    {
        // Arrange — SpotPrice must be > 0; passing 0 triggers InvalidOperationException → 400
        var dto = new
        {
            InstrumentId = "PRICING_QUOTE2",
            SpotPrice = 0m,
            StrikePrice = 1040.00m,
            Volatility = 0.20m,
            RiskFreeRate = 0.05m,
            TimeToExpiry = 0.5m,
            Model = "Market"
        };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");

        // Act
        var response = await _client.PostAsync("/api/pricing/quote", content, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetQuoteEndpoint_ReturnsQuote()
    {
        // Arrange — create a quote first
        var quoteId = await ComputeQuoteAsync("PRICING_QUOTE3", 1050m, 1040m, 0.20m, 0.05m, 0.5m, PricingModel.Market);

        // Act
        var response = await _client.GetAsync($"/api/pricing/quote/{quoteId}", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var quote = await response.Content.ReadFromJsonAsync<PricingQuote>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(quote);
        Assert.Equal(quoteId, quote.QuoteId);
        Assert.Equal("PRICING_QUOTE3", quote.InstrumentId);
    }

    [Fact]
    public async Task GetQuoteEndpoint_UnknownQuote_ReturnsNotFound()
    {
        // Act
        var response = await _client.GetAsync("/api/pricing/quote/does-not-exist", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetQuotesByInstrumentEndpoint_ReturnsQuotes()
    {
        // Arrange — two quotes for PRICING_QUOTE4, one for PRICING_QUOTE5
        await ComputeQuoteAsync("PRICING_QUOTE4", 1050m, 1040m, 0.20m, 0.05m, 0.5m, PricingModel.Market);
        await ComputeQuoteAsync("PRICING_QUOTE4", 1052m, 1042m, 0.22m, 0.05m, 0.5m, PricingModel.Market);
        await ComputeQuoteAsync("PRICING_QUOTE5", 1.27m, 1.26m, 0.18m, 0.05m, 0.5m, PricingModel.Market);

        // Act
        var response = await _client.GetAsync("/api/pricing/quotes/instrument/PRICING_QUOTE4", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var quotes = await response.Content.ReadFromJsonAsync<List<PricingQuote>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(quotes);
        Assert.Equal(2, quotes.Count);
        Assert.All(quotes, q => Assert.Equal("PRICING_QUOTE4", q.InstrumentId));
    }

    [Fact]
    public async Task GetLatestQuoteEndpoint_ReturnsLatestQuote()
    {
        // Arrange — two quotes for PRICING_QUOTE6; latest is the last one added
        await ComputeQuoteAsync("PRICING_QUOTE6", 1050m, 1040m, 0.20m, 0.05m, 0.5m, PricingModel.Market);
        var latestId = await ComputeQuoteAsync("PRICING_QUOTE6", 1052m, 1042m, 0.22m, 0.05m, 0.5m, PricingModel.BlackScholes);

        // Act
        var response = await _client.GetAsync("/api/pricing/quotes/instrument/PRICING_QUOTE6/latest", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var quote = await response.Content.ReadFromJsonAsync<PricingQuote>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(quote);
        Assert.Equal(latestId, quote.QuoteId);
    }

    [Fact]
    public async Task GetLatestQuoteEndpoint_UnknownInstrument_ReturnsNotFound()
    {
        // Act
        var response = await _client.GetAsync("/api/pricing/quotes/instrument/UNKNOWN/latest", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetQuotesByModelEndpoint_ReturnsQuotes()
    {
        // Arrange — one Market quote for PRICING_QUOTE7, one BlackScholes quote for PRICING_QUOTE7
        await ComputeQuoteAsync("PRICING_QUOTE7", 1050m, 1040m, 0.20m, 0.05m, 0.5m, PricingModel.Market);
        await ComputeQuoteAsync("PRICING_QUOTE7", 300m, 295m, 0.30m, 0.05m, 0.5m, PricingModel.BlackScholes);

        // Act
        var response = await _client.GetAsync("/api/pricing/quotes/model/BlackScholes", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var quotes = await response.Content.ReadFromJsonAsync<List<PricingQuote>>(_jsonOptions, TestContext.Current.CancellationToken);
        // The model endpoint returns ALL quotes for the given model across all instruments.
        // With shared in-memory repository, other test data may also appear. Verify our expected quote exists.
        Assert.Contains(quotes!, q => q.InstrumentId == "PRICING_QUOTE7" && q.Model == PricingModel.BlackScholes);
    }

    [Fact]
    public async Task RemoveQuoteEndpoint_RemovesQuote()
    {
        // Arrange
        var quoteId = await ComputeQuoteAsync("PRICING_QUOTE8", 1050m, 1040m, 0.20m, 0.05m, 0.5m, PricingModel.Market);

        // Act
        var response = await _client.DeleteAsync($"/api/pricing/quote/{quoteId}", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        // Verify gone
        var getResponse = await _client.GetAsync($"/api/pricing/quote/{quoteId}", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task RemoveQuoteEndpoint_UnknownQuote_ReturnsNotFound()
    {
        // Act
        var response = await _client.DeleteAsync("/api/pricing/quote/does-not-exist", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetQuotesByModelEndpoint_ReturnsMarketQuotes()
    {
        // Arrange — one Market quote for PRICING_QUOTE7, one BlackScholes quote for PRICING_QUOTE7
        await ComputeQuoteAsync("PRICING_QUOTE7", 1050m, 1040m, 0.20m, 0.05m, 0.5m, PricingModel.Market);
        await ComputeQuoteAsync("PRICING_QUOTE7", 300m, 295m, 0.30m, 0.05m, 0.5m, PricingModel.BlackScholes);

        // Act
        var response = await _client.GetAsync("/api/pricing/quotes/model/Market", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var quotes = await response.Content.ReadFromJsonAsync<List<PricingQuote>>(_jsonOptions, TestContext.Current.CancellationToken);
        // The model endpoint returns ALL quotes for the given model across all instruments.
        // With shared in-memory repository, other test data may also appear. Verify our expected quote exists.
        Assert.Contains(quotes!, q => q.InstrumentId == "PRICING_QUOTE7" && q.Model == PricingModel.Market);
    }

    [Fact]
    public async Task GetFxRatesEndpoint_ReturnsCannedRates()
    {
        // Act — lowercase inputs are normalized to uppercase ISO codes by the service
        var response = await _client.GetAsync(
            "/api/pricing/fx/latest?baseCurrency=usd&quoteCurrencies=eur&quoteCurrencies=gbp",
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rates = await response.Content.ReadFromJsonAsync<FxReferenceRates>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(rates);
        Assert.Equal("USD", rates.BaseCurrency);
        Assert.Equal(0.85134m, rates.Rates["EUR"]);
        Assert.Equal(0.73921m, rates.Rates["GBP"]);
        Assert.Equal(2, rates.Rates.Count);
        Assert.False(DateTimeOffset.UtcNow - rates.FetchedAtUtc > TimeSpan.FromMinutes(5));
        // The fake provider must have seen the normalized (uppercase) inputs.
        Assert.Equal("USD", _factory.InMemoryFxRateProvider.LastBaseCurrency);
        Assert.Equal(new[] { "EUR", "GBP" }, _factory.InMemoryFxRateProvider.LastQuoteCurrencies!.ToArray());
    }

    [Fact]
    public async Task GetFxRatesEndpoint_MissingQuoteCurrencies_ReturnsBadRequest()
    {
        // Act — no quoteCurrencies at all: validation requires at least one
        var response = await _client.GetAsync("/api/pricing/fx/latest?baseCurrency=USD", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetFxRatesEndpoint_InvalidBaseCurrency_ReturnsBadRequest()
    {
        // Act — 'DOLLAR' is not a three-letter ISO-4217 code
        var response = await _client.GetAsync(
            "/api/pricing/fx/latest?baseCurrency=DOLLAR&quoteCurrencies=EUR",
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetFxRatesEndpoint_UnknownBaseCurrency_ReturnsBadRequest()
    {
        // Act — CAD is not in the fake provider's canned table
        var response = await _client.GetAsync(
            "/api/pricing/fx/latest?baseCurrency=CAD&quoteCurrencies=USD",
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- helpers ----

    private async Task<string> ComputeQuoteAsync(string instrumentId, decimal spotPrice, decimal strikePrice,
        decimal volatility, decimal riskFreeRate, decimal timeToExpiry, PricingModel model)
    {
        var dto = new
        {
            InstrumentId = instrumentId,
            SpotPrice = spotPrice,
            StrikePrice = strikePrice,
            Volatility = volatility,
            RiskFreeRate = riskFreeRate,
            TimeToExpiry = timeToExpiry,
            Model = model
        };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync("/api/pricing/quote", content, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var quote = await response.Content.ReadFromJsonAsync<PricingQuote>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(quote);
        return quote.QuoteId;
    }
}

/// <summary>
/// Custom WebApplicationFactory that spins up the Pricing Minimal API host using the
/// same Program.cs entry point. The pricing quote repository is replaced with an
/// in-memory double registered as a singleton so data persists across requests.
/// A dummy connection string is supplied so the SQL infrastructure registration
/// doesn't throw at host build time; the override below is what actually
/// gets used for the requests in these tests.
/// </summary>
public class PricingApiWebApplicationFactory : WebApplicationFactory<PricingApiProgram::Program>
{
    public InMemoryPricingQuoteRepository InMemoryQuoteRepository { get; } = new();
    public InMemoryFxRateProvider InMemoryFxRateProvider { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Dummy connection string so the Pricing SQL infrastructure registration
        // doesn't throw at host build time; the override below is what actually
        // gets used for the requests in these tests.
        builder.UseSetting("ConnectionStrings:BexSql",
            "Server=.;Database=PricingTest;Integrated Security=true;TrustServerCertificate=true;");

        builder.ConfigureTestServices(services =>
        {
            // Singleton so the in-memory data persists across the multiple
            // HTTP requests within one test (POST → GET).
            services.AddSingleton<IPricingQuoteRepository>(InMemoryQuoteRepository);

            // Stand in for the no-key Frankfurter / ECB provider so the FX
            // endpoint tests use canned rates and never hit the network.
            services.AddSingleton<IFxRateProvider>(InMemoryFxRateProvider);
        });
    }
}