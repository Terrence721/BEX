namespace BEX.Pricing.Domain;

/// <summary>
/// A snapshot of reference FX rates for a base currency: the reference date
/// (when the rates were fixed by the source) plus the rates to a set of
/// quote currencies, and when the snapshot was fetched.
/// </summary>
public sealed record FxReferenceRates(
    string BaseCurrency,
    DateOnly RateDate,
    IReadOnlyDictionary<string, decimal> Rates,
    DateTimeOffset FetchedAtUtc);

/// <summary>
/// Provides reference FX rates. The no-key default implementation is backed by
/// the public Frankfurter / ECB reference-rate service; implementations are
/// expected to cache the (daily) rates rather than hit the network on every call.
/// </summary>
public interface IFxRateProvider
{
    /// <summary>
    /// Gets the latest reference rates for <paramref name="baseCurrency"/> against
    /// each of <paramref name="quoteCurrencies"/>.
    /// </summary>
    Task<FxReferenceRates> GetLatestRatesAsync(
        string baseCurrency,
        IEnumerable<string> quoteCurrencies,
        CancellationToken cancellationToken = default);
}
