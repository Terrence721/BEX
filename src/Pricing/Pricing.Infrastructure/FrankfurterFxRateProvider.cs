using System.Net.Http.Json;
using BEX.Pricing.Domain;
using Microsoft.Extensions.Logging;

namespace BEX.Pricing.Infrastructure;

/// <summary>
/// No-key reference FX rates from the public Frankfurter service (ECB reference
/// rates, published once per business day). Frankfurter is not an exchange feed:
/// it is a daily-fixing reference source, so results are cached in memory and
/// re-fetched only once the cache age exceeds the TTL. The base/quotes pair is
/// part of the cache key so different currency sets stay independent.
/// </summary>
public sealed class FrankfurterFxRateProvider : IFxRateProvider
{
    private const string DefaultApiBase = "https://api.frankfurter.app";

    private readonly HttpClient _httpClient;
    private readonly ILogger<FrankfurterFxRateProvider> _logger;
    private readonly TimeSpan _cacheTtl;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, (FxReferenceRates Rates, DateTimeOffset FetchedAtUtc)> _cache = new();
    private readonly object _cacheLock = new();

    public FrankfurterFxRateProvider(
        HttpClient httpClient,
        ILogger<FrankfurterFxRateProvider> logger,
        TimeSpan? cacheTtl = null)
    {
        _httpClient = httpClient;
        _logger = logger;
        // Rates are a daily fixing; a 1-hour TTL keeps the ticker light while
        // still picking up a new ECB fix on the next business day.
        _cacheTtl = cacheTtl ?? TimeSpan.FromHours(1);
    }

    public async Task<FxReferenceRates> GetLatestRatesAsync(
        string baseCurrency,
        IEnumerable<string> quoteCurrencies,
        CancellationToken cancellationToken = default)
    {
        var quotes = quoteCurrencies.Where(q => !string.IsNullOrWhiteSpace(q)).ToList();
        var key = $"{baseCurrency.ToUpperInvariant()}|{string.Join(",", quotes.Select(q => q.ToUpperInvariant()))}";

        if (_cache.TryGetValue(key, out var hit) &&
            DateTimeOffset.UtcNow - hit.FetchedAtUtc < _cacheTtl)
        {
            return hit.Rates with { BaseCurrency = baseCurrency.ToUpperInvariant() };
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            // Re-check under the gate: another call may have refreshed this pair
            // while we were waiting.
            if (_cache.TryGetValue(key, out var recheck) &&
                DateTimeOffset.UtcNow - recheck.FetchedAtUtc < _cacheTtl)
            {
                return recheck.Rates with { BaseCurrency = baseCurrency.ToUpperInvariant() };
            }

            var rates = await FetchFromFrankfurterAsync(baseCurrency, quotes, cancellationToken);
            _cache[key] = (rates, DateTimeOffset.UtcNow);
            return rates;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<FxReferenceRates> FetchFromFrankfurterAsync(
        string baseCurrency,
        IReadOnlyCollection<string> quoteCurrencies,
        CancellationToken cancellationToken)
    {
        string apiBase;
        if (_httpClient.BaseAddress is not null)
        {
            apiBase = _httpClient.BaseAddress.ToString().TrimEnd('/');
        }
        else
        {
            // HttpClient without a configured base address (e.g. unit tests that inject a bare client):
            // fall back to the public Frankfurter endpoint.
            apiBase = DefaultApiBase;
        }

        var query = string.Join(",", quoteCurrencies);
        var requestUri = new Uri($"{apiBase}/latest?base={Uri.EscapeDataString(baseCurrency)}&symbols={Uri.EscapeDataString(query)}");

        var safeBaseCurrency = SanitizeForLog(baseCurrency);
        var safeQuery = SanitizeForLog(query);
        _logger.LogInformation("Fetching reference FX rates from {ApiBase} (base {Base}, quotes {Quotes})", apiBase, safeBaseCurrency, safeQuery);

        var response = await _httpClient.GetAsync(requestUri, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<FrankfurterLatestResponse>()
            ?? throw new InvalidOperationException("Frankfurter returned an empty payload.");

        if (!string.Equals(payload.Base, baseCurrency, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Frankfurter response base currency '{payload.Base}' does not match requested '{baseCurrency}'.");
        }

        var fetchedAt = DateTimeOffset.UtcNow;
        var rates = new Dictionary<string, decimal>(quoteCurrencies.Count, StringComparer.Ordinal);
        foreach (var quote in quoteCurrencies)
        {
            if (!payload.Rates.TryGetValue(quote, out var rate))
            {
                throw new InvalidOperationException($"Frankfurter response has no rate for quote currency '{quote}'.");
            }
            rates[quote] = rate;
        }

        return new FxReferenceRates(baseCurrency.ToUpperInvariant(), payload.Date, rates, fetchedAt);
    }

    private static string SanitizeForLog(string value)
    {
        return value.Replace("\r", string.Empty).Replace("\n", string.Empty);
    }

    /// <summary>
    /// Frankfurter latest-response shape: { "base": "USD", "date": "2026-12-25", "rates": { "EUR": 0.92 } }.
    /// </summary>
    private sealed record FrankfurterLatestResponse
    {
        public string Base { get; init; } = default!;
        public DateOnly Date { get; init; }
        public Dictionary<string, decimal> Rates { get; init; } = new();
    }
}
