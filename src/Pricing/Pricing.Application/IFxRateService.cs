using BEX.Pricing.Domain;

namespace BEX.Pricing.Application;

/// <summary>
/// Application service that exposes reference FX rates to callers, validating
/// inputs before delegating to the underlying <see cref="IFxRateProvider"/>.
/// </summary>
public interface IFxRateService
{
    /// <summary>
    /// Gets the latest reference rates for <paramref name="baseCurrency"/> against
    /// each of <paramref name="quoteCurrencies"/>. Blank base/quote inputs are
    /// rejected with <see cref="InvalidOperationException"/> (mapped to HTTP 400).
    /// </summary>
    Task<FxReferenceRates> GetLatestRatesAsync(
        string baseCurrency,
        IEnumerable<string> quoteCurrencies,
        CancellationToken cancellationToken = default);
}
