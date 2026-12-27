using BEX.Pricing.Domain;

namespace BEX.Integration.Tests.InMemory;

/// <summary>
/// In-memory <see cref="IFxRateProvider"/> with canned reference rates, standing in
/// for the Frankfurter / ECB provider so the FX endpoint tests never touch the network.
/// </summary>
public sealed class InMemoryFxRateProvider : IFxRateProvider
{
    private static readonly DateOnly FixedDate = new(2026, 12, 25);

    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>> _rates;

    /// <summary>
    /// Creates the provider with a default set of canned rates (USD base by default).
    /// </summary>
    public InMemoryFxRateProvider() : this(new Dictionary<string, IReadOnlyDictionary<string, decimal>>
    {
        ["USD"] = new Dictionary<string, decimal>
        {
            ["EUR"] = 0.85134m,
            ["GBP"] = 0.73921m,
            ["JPY"] = 154.320m,
            ["CHF"] = 0.88945m
        }
    })
    {
    }

    public InMemoryFxRateProvider(IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>> rates)
    {
        _rates = rates;
    }

    public int CallCount { get; private set; }
    public string? LastBaseCurrency { get; private set; }
    public IReadOnlyList<string>? LastQuoteCurrencies { get; private set; }

    public Task<FxReferenceRates> GetLatestRatesAsync(
        string baseCurrency,
        IEnumerable<string> quoteCurrencies,
        CancellationToken cancellationToken = default)
    {
        CallCount++;
        LastBaseCurrency = baseCurrency;
        var quotes = quoteCurrencies.ToList();
        LastQuoteCurrencies = quotes;

        var requestedBase = baseCurrency.ToUpperInvariant();
        if (!_rates.TryGetValue(requestedBase, out var baseRates))
        {
            throw new InvalidOperationException($"Canned FX rates are not registered for base currency '{requestedBase}'.");
        }

        var rates = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var quote in quotes)
        {
            if (!baseRates.TryGetValue(quote, out var rate))
            {
                throw new InvalidOperationException($"Canned FX rates have no rate for quote currency '{quote}'.");
            }
            rates[quote] = rate;
        }

        var snapshot = new FxReferenceRates(requestedBase, FixedDate, rates, DateTimeOffset.UtcNow);
        return Task.FromResult(snapshot);
    }
}
