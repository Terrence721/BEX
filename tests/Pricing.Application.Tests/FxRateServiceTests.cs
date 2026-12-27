using BEX.Pricing.Domain;

namespace BEX.Pricing.Application.Tests;

/// <summary>
/// Unit tests for <see cref="FxRateService"/>: input validation (normalization,
/// ISO-4217 shape checks) and delegation to the <see cref="IFxRateProvider"/>.
/// </summary>
public class FxRateServiceTests
{
    private readonly RecordingFxRateProvider _provider;
    private readonly FxRateService _service;

    public FxRateServiceTests()
    {
        _provider = new RecordingFxRateProvider();
        _service = new FxRateService(_provider);
    }

    [Fact]
    public async Task GetLatestRates_NormalizesInputsAndDelegates()
    {
        // Act
        var result = await _service.GetLatestRatesAsync(
            "usd", new[] { "eur", "eur", "GBP" }, TestContext.Current.CancellationToken);

        // Assert — deduped, uppercase inputs reach the provider untouched
        Assert.Equal("USD", _provider.BaseCurrency);
        Assert.Equal(new[] { "EUR", "GBP" }, _provider.QuoteCurrencies);
        Assert.Same(_provider.Snapshot, result);
        Assert.Equal("USD", result.BaseCurrency);
    }

    [Fact]
    public async Task GetLatestRates_EmptyOrBlankBaseCurrency_Throws()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.GetLatestRatesAsync(" ", new[] { "EUR" }, TestContext.Current.CancellationToken));
        Assert.Contains("Base currency", ex.Message);
    }

    [Fact]
    public async Task GetLatestRates_NonIsoBaseCurrency_Throws()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.GetLatestRatesAsync("DOLLAR", new[] { "EUR" }, TestContext.Current.CancellationToken));
        Assert.Contains("three-letter", ex.Message);
    }

    [Fact]
    public async Task GetLatestRates_NoQuoteCurrencies_Throws()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.GetLatestRatesAsync("USD", Array.Empty<string>(), TestContext.Current.CancellationToken));
        Assert.Contains("At least one quote currency", ex.Message);
    }

    [Fact]
    public async Task GetLatestRates_BlankQuoteCurrenciesOnly_Throws()
    {
        // Blanks are filtered out; an all-blank list leaves no quotes.
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.GetLatestRatesAsync("USD", new[] { " ", "" }, TestContext.Current.CancellationToken));
        Assert.Contains("At least one quote currency", ex.Message);
    }

    [Fact]
    public async Task GetLatestRates_NonIsoQuoteCurrency_Throws()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.GetLatestRatesAsync("USD", new[] { "EURO" }, TestContext.Current.CancellationToken));
        Assert.Contains("All quote currencies", ex.Message);
    }

    // ---- fake ----

    /// <summary>
    /// Records the arguments it is handed and returns a fixed snapshot, so tests
    /// can assert on normalization without any network access.
    /// </summary>
    private sealed class RecordingFxRateProvider : IFxRateProvider
    {
        public FxReferenceRates Snapshot { get; } = new(
            "USD",
            DateOnly.FromDateTime(DateTime.UtcNow),
            new Dictionary<string, decimal> { ["EUR"] = 0.85m, ["GBP"] = 0.74m },
            DateTimeOffset.UtcNow);

        public string? BaseCurrency { get; private set; }
        public IReadOnlyList<string>? QuoteCurrencies { get; private set; }

        public Task<FxReferenceRates> GetLatestRatesAsync(
            string baseCurrency,
            IEnumerable<string> quoteCurrencies,
            CancellationToken cancellationToken = default)
        {
            BaseCurrency = baseCurrency;
            QuoteCurrencies = quoteCurrencies.ToList();
            return Task.FromResult(Snapshot);
        }
    }
}
