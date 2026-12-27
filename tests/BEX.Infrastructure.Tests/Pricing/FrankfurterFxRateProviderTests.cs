using System.Net;
using System.Text;
using BEX.Pricing.Domain;
using Microsoft.Extensions.Logging.Abstractions;

namespace BEX.Pricing.Infrastructure.Tests;

/// <summary>
/// Hermetic tests for <see cref="Pricing.Infrastructure.FrankfurterFxRateProvider"/>.
/// Every call goes through <see cref="FakeHttpHandler"/>, so the suite never touches
/// api.frankfurter.app — it passes offline on CI with no network access.
/// </summary>
public sealed class FrankfurterFxRateProviderTests
{
    private const string UsdEurGbp = """{"base":"USD","date":"2026-12-24","rates":{"EUR":0.92,"GBP":0.79}}""";
    private const string UsdEur = """{"base":"USD","date":"2026-12-24","rates":{"EUR":0.92}}""";

    [Fact]
    public async Task GetLatestRatesAsync_ReturnsRatesForEveryRequestedQuote()
    {
        // Arrange
        var handler = new FakeHttpHandler().AppendJson(UsdEurGbp);
        var provider = Provider(handler);

        // Act
        var rates = await provider.GetLatestRatesAsync(
            "USD", new[] { "EUR", "GBP" }, TestContext.Current.CancellationToken);

        // Assert - payload mapped into the domain record
        Assert.Equal("USD", rates.BaseCurrency);
        Assert.Equal(new DateOnly(2026, 12, 24), rates.RateDate);
        Assert.Equal(2, rates.Rates.Count);
        Assert.Equal(0.92m, rates.Rates["EUR"]);
        Assert.Equal(0.79m, rates.Rates["GBP"]);
        Assert.True((DateTimeOffset.UtcNow - rates.FetchedAtUtc).Duration() < TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task GetLatestRatesAsync_QueriesTheDefaultFrankfurterEndpointWithBaseAndSymbols()
    {
        // Arrange - a bare HttpClient (no BaseAddress) falls back to the public endpoint
        var handler = new FakeHttpHandler().AppendJson(UsdEurGbp);
        var provider = Provider(handler);

        // Act
        await provider.GetLatestRatesAsync(
            "USD", new[] { "EUR", "GBP" }, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(1, handler.RequestCount);
        var uri = new Uri(handler.RequestUris[0]);
        Assert.Equal("https://api.frankfurter.app/latest", $"{uri.Scheme}://{uri.Host}{uri.AbsolutePath}");
        var query = Uri.UnescapeDataString(uri.Query);
        Assert.Contains("base=USD", query);
        Assert.Contains("symbols=EUR,GBP", query);
    }

    [Fact]
    public async Task GetLatestRatesAsync_UsesTheHttpClientBaseAddressWhenConfigured()
    {
        // Arrange - mirrors DI's FxRates:BaseAddress override
        var handler = new FakeHttpHandler().AppendJson(UsdEurGbp);
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://fx.internal.test/frankfurter/") };
        var provider = new FrankfurterFxRateProvider(httpClient, NullLogger<FrankfurterFxRateProvider>.Instance);

        // Act
        await provider.GetLatestRatesAsync(
            "USD", new[] { "EUR" }, TestContext.Current.CancellationToken);

        // Assert - BaseAddress wins over the public endpoint, trailing slash trimmed
        Assert.Equal("https://fx.internal.test/frankfurter/latest",
            handler.RequestUris[0][..("https://fx.internal.test/frankfurter/latest").Length]);
    }

    [Fact]
    public async Task GetLatestRatesAsync_RepeatsForSameBaseAndQuotes_UseTheCache()
    {
        // Arrange - only one canned response: a second HTTP call would throw
        var handler = new FakeHttpHandler().AppendJson(UsdEurGbp);
        var provider = Provider(handler);

        // Act
        var first = await provider.GetLatestRatesAsync(
            "USD", new[] { "EUR", "GBP" }, TestContext.Current.CancellationToken);
        var second = await provider.GetLatestRatesAsync(
            "USD", new[] { "EUR", "GBP" }, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(1, handler.RequestCount);
        Assert.Equal(first.Rates["EUR"], second.Rates["EUR"]);
        Assert.Equal(first.Rates["GBP"], second.Rates["GBP"]);
        Assert.Equal(first.RateDate, second.RateDate);
    }

    [Fact]
    public async Task GetLatestRatesAsync_CacheKeyNormalizesBaseCurrencyCase()
    {
        // Arrange
        var handler = new FakeHttpHandler().AppendJson(UsdEurGbp);
        var provider = Provider(handler);

        // Act - same pair, base spelled lower then upper. Quotes stay uppercase because the
        // provider queries the response's rate keys with the caller's spelling verbatim (see
        // the test below), so a lowercase quote never reaches the cache at all.
        var lower = await provider.GetLatestRatesAsync(
            "usd", new[] { "EUR", "GBP" }, TestContext.Current.CancellationToken);
        var upper = await provider.GetLatestRatesAsync(
            "USD", new[] { "EUR", "GBP" }, TestContext.Current.CancellationToken);

        // Assert - one fetch, base normalized to upper in both results
        Assert.Equal(1, handler.RequestCount);
        Assert.Equal("USD", lower.BaseCurrency);
        Assert.Equal("USD", upper.BaseCurrency);
        Assert.Equal(0.92m, upper.Rates["EUR"]);
    }

    [Fact]
    public async Task GetLatestRatesAsync_LowercaseQuoteSpelling_IsLookedUpVerbatimAndFails()
    {
        // Arrange
        var handler = new FakeHttpHandler().AppendJson(UsdEurGbp);
        var provider = Provider(handler);

        // Act - the cache KEY is uppercased, but the rate lookup uses the caller's quote
        // spelling, and Frankfurter answers with uppercase keys. Pinning today's behaviour:
        // a lowercase quote is a fetch-and-miss, not a case-insensitive hit. Worth fixing in
        // the provider (uppercase both the query and the lookup); if that happens, this test
        // should be replaced by a case-insensitive-hit test rather than deleted.
        //
        // Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            provider.GetLatestRatesAsync("USD", new[] { "eur" }, TestContext.Current.CancellationToken));
        Assert.Contains("has no rate for quote currency 'eur'.", ex.Message);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task GetLatestRatesAsync_ReorderedQuoteListRefetchesBecauseTheCacheKeyIsOrdered()
    {
        // Arrange
        var handler = new FakeHttpHandler().AppendJson(UsdEurGbp).AppendJson(UsdEurGbp);
        var provider = Provider(handler);

        // Act
        await provider.GetLatestRatesAsync("USD", new[] { "EUR", "GBP" }, TestContext.Current.CancellationToken);
        await provider.GetLatestRatesAsync("USD", new[] { "GBP", "EUR" }, TestContext.Current.CancellationToken);

        // Assert - the key is the caller's quote order, so a reordered list is a second entry
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task GetLatestRatesAsync_DifferentQuoteSetsStayIndependentInCache()
    {
        // Arrange
        var handler = new FakeHttpHandler().AppendJson(UsdEur).AppendJson(UsdEurGbp);
        var provider = Provider(handler);

        // Act
        var eurOnly = await provider.GetLatestRatesAsync("USD", new[] { "EUR" }, TestContext.Current.CancellationToken);
        var eurGbp = await provider.GetLatestRatesAsync("USD", new[] { "EUR", "GBP" }, TestContext.Current.CancellationToken);
        var eurOnlyAgain = await provider.GetLatestRatesAsync("USD", new[] { "EUR" }, TestContext.Current.CancellationToken);

        // Assert - the third call reused its own entry, not the wider one
        Assert.Equal(2, handler.RequestCount);
        Assert.Single(eurOnly.Rates);
        Assert.Equal(2, eurGbp.Rates.Count);
        Assert.Equal(0.79m, eurGbp.Rates["GBP"]);
        Assert.Equal(eurOnly.Rates["EUR"], eurOnlyAgain.Rates["EUR"]);
    }

    [Fact]
    public async Task GetLatestRatesAsync_DifferentBaseCurrencyIsItsOwnCacheEntry()
    {
        // Arrange
        var handler = new FakeHttpHandler()
            .AppendJson(UsdEur)
            .AppendJson("""{"base":"EUR","date":"2026-12-24","rates":{"USD":1.09}}""");
        var provider = Provider(handler);

        // Act
        var usdBase = await provider.GetLatestRatesAsync("USD", new[] { "EUR" }, TestContext.Current.CancellationToken);
        var eurBase = await provider.GetLatestRatesAsync("EUR", new[] { "USD" }, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2, handler.RequestCount);
        Assert.Equal("USD", usdBase.BaseCurrency);
        Assert.Equal("EUR", eurBase.BaseCurrency);
        Assert.Equal(1.09m, eurBase.Rates["USD"]);
    }

    [Fact]
    public async Task GetLatestRatesAsync_RefetchesOnceTheTtlExpires()
    {
        // Arrange - a 1-tick TTL makes every call a miss
        var handler = new FakeHttpHandler()
            .AppendJson("""{"base":"USD","date":"2026-12-23","rates":{"EUR":0.91}}""")
            .AppendJson("""{"base":"USD","date":"2026-12-24","rates":{"EUR":0.92}}""");
        using var httpClient = new HttpClient(handler);
        var provider = new FrankfurterFxRateProvider(
            httpClient, NullLogger<FrankfurterFxRateProvider>.Instance, TimeSpan.FromTicks(1));

        // Act
        var stale = await provider.GetLatestRatesAsync("USD", new[] { "EUR" }, TestContext.Current.CancellationToken);
        var fresh = await provider.GetLatestRatesAsync("USD", new[] { "EUR" }, TestContext.Current.CancellationToken);

        // Assert - both fetched, and the second carries the newer ECB fix
        Assert.Equal(2, handler.RequestCount);
        Assert.Equal(0.91m, stale.Rates["EUR"]);
        Assert.Equal(0.92m, fresh.Rates["EUR"]);
        Assert.Equal(new DateOnly(2026, 12, 24), fresh.RateDate);
    }

    [Fact]
    public async Task GetLatestRatesAsync_BlankQuoteEntriesAreSkippedNotRejected()
    {
        // Arrange
        var handler = new FakeHttpHandler().AppendJson(UsdEur);
        var provider = Provider(handler);

        // Act - blank/null quotes are filtered out before the request. The null! stands for a
        // null that a caller reading symbols off a config array could hand in.
        var rates = await provider.GetLatestRatesAsync(
            "USD", new[] { "EUR", " ", null!, "" }, TestContext.Current.CancellationToken);

        // Assert - the request asked for EUR only and the result holds EUR only
        Assert.Single(rates.Rates);
        Assert.Equal(1, handler.RequestCount);
        Assert.Contains("symbols=EUR", Uri.UnescapeDataString(new Uri(handler.RequestUris[0]).Query));
    }

    [Fact]
    public async Task GetLatestRatesAsync_ResponseBaseDoesNotMatchRequest_Throws()
    {
        // Arrange - provider asked for USD, Frankfurter answers in EUR
        var handler = new FakeHttpHandler()
            .AppendJson("""{"base":"EUR","date":"2026-12-24","rates":{"USD":1.09}}""");
        var provider = Provider(handler);

        // Act
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            provider.GetLatestRatesAsync("USD", new[] { "EUR" }, TestContext.Current.CancellationToken));

        // Assert
        Assert.Contains("does not match requested 'USD'", ex.Message);
    }

    [Fact]
    public async Task GetLatestRatesAsync_ResponseWithoutBase_IsReportedAsABaseMismatch()
    {
        // Arrange - payload is valid JSON but carries no base currency
        var handler = new FakeHttpHandler().AppendJson("{}");
        var provider = Provider(handler);

        // Act
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            provider.GetLatestRatesAsync("USD", new[] { "EUR" }, TestContext.Current.CancellationToken));

        // Assert - the base guard fires before the missing-quote guard
        Assert.Contains("does not match requested 'USD'", ex.Message);
    }

    [Fact]
    public async Task GetLatestRatesAsync_ResponseMissingARequestedQuote_Throws()
    {
        // Arrange - GBP was requested but the daily fixing does not carry it
        var handler = new FakeHttpHandler().AppendJson(UsdEur);
        var provider = Provider(handler);

        // Act
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            provider.GetLatestRatesAsync("USD", new[] { "EUR", "GBP" }, TestContext.Current.CancellationToken));

        // Assert
        Assert.Contains("has no rate for quote currency 'GBP'", ex.Message);
    }

    [Fact]
    public async Task GetLatestRatesAsync_NonSuccessStatusCode_ThrowsHttpRequestException()
    {
        // Arrange
        var handler = new FakeHttpHandler().AppendStatus(HttpStatusCode.TooManyRequests);
        var provider = Provider(handler);

        // Act & Assert - EnsureSuccessStatusCode surfaces the HTTP failure
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            provider.GetLatestRatesAsync("USD", new[] { "EUR" }, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetLatestRatesAsync_FailedFetchIsNotCached_NextCallRecovers()
    {
        // Arrange
        var handler = new FakeHttpHandler()
            .AppendStatus(HttpStatusCode.NotFound)
            .AppendJson(UsdEur);
        var provider = Provider(handler);

        // Act
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            provider.GetLatestRatesAsync("USD", new[] { "EUR" }, TestContext.Current.CancellationToken));
        var recovered = await provider.GetLatestRatesAsync(
            "USD", new[] { "EUR" }, TestContext.Current.CancellationToken);

        // Assert - a failure leaves no cache entry behind
        Assert.Equal(2, handler.RequestCount);
        Assert.Equal(0.92m, recovered.Rates["EUR"]);
    }

    [Fact]
    public async Task GetLatestRatesAsync_ConcurrentIdenticalCalls_FetchOnceThroughTheGate()
    {
        // Arrange - only one canned response: a second HTTP call would throw
        var handler = new FakeHttpHandler().AppendJson(UsdEurGbp);
        var provider = Provider(handler);

        // Act - three callers race for the same uncached pair
        var tasks = Enumerable.Range(0, 3)
            .Select(_ => provider.GetLatestRatesAsync("USD", new[] { "EUR", "GBP" }, TestContext.Current.CancellationToken))
            .ToList();
        var results = await Task.WhenAll(tasks);

        // Assert - the losers pick up the entry the winner stored under the gate
        Assert.Equal(1, handler.RequestCount);
        Assert.All(results, rates =>
        {
            Assert.Equal(0.92m, rates.Rates["EUR"]);
            Assert.Equal(0.79m, rates.Rates["GBP"]);
        });
    }

    private static FrankfurterFxRateProvider Provider(FakeHttpHandler handler)
    {
        var httpClient = new HttpClient(handler);
        return new FrankfurterFxRateProvider(httpClient, NullLogger<FrankfurterFxRateProvider>.Instance);
    }

    /// <summary>
    /// Canned-response <see cref="HttpMessageHandler"/>: responses are queued in order and
    /// the handler yields so concurrent callers actually interleave on the provider's gate.
    /// Running out of canned responses is a loud failure rather than a silent extra fetch.
    /// </summary>
    private sealed class FakeHttpHandler : HttpMessageHandler
    {
        private readonly List<(HttpStatusCode Status, string? Json)> _responses = new();
        private int _index;

        /// <summary>Request URIs, captured as strings because HttpClient disposes the request message.</summary>
        public List<string> RequestUris { get; } = new();

        public int RequestCount => RequestUris.Count;

        public FakeHttpHandler AppendJson(string json, HttpStatusCode status = HttpStatusCode.OK)
        {
            _responses.Add((status, json));
            return this;
        }

        public FakeHttpHandler AppendStatus(HttpStatusCode status)
        {
            _responses.Add((status, null));
            return this;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUris.Add(request.RequestUri?.ToString() ?? string.Empty);

            // Force a real await so racing callers queue on the provider's SemaphoreSlim.
            await Task.Yield();

            if (_index >= _responses.Count)
            {
                throw new InvalidOperationException(
                    $"FakeHttpHandler received request #{RequestCount} but only {_responses.Count} canned response(s) were queued.");
            }

            var (status, json) = _responses[_index++];
            var response = new HttpResponseMessage(status);
            if (json is not null)
            {
                response.Content = new StringContent(json, Encoding.UTF8, "application/json");
            }
            return response;
        }
    }
}
