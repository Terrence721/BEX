using BEX.Pricing.Domain;

namespace BEX.Pricing.Application;

/// <summary>
/// Validates currency inputs and delegates to the <see cref="IFxRateProvider"/>.
/// </summary>
public sealed class FxRateService : IFxRateService
{
    private readonly IFxRateProvider _fxRateProvider;

    public FxRateService(IFxRateProvider fxRateProvider)
    {
        _fxRateProvider = fxRateProvider;
    }

    public Task<FxReferenceRates> GetLatestRatesAsync(
        string baseCurrency,
        IEnumerable<string> quoteCurrencies,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(baseCurrency))
        {
            throw new InvalidOperationException("Base currency is required.");
        }

        var baseUpper = baseCurrency.ToUpperInvariant();
        if (baseUpper.Length != 3)
        {
            throw new InvalidOperationException($"Base currency '{baseCurrency}' is not a three-letter ISO-4217 code.");
        }

        var quotes = quoteCurrencies
            .Where(q => !string.IsNullOrWhiteSpace(q))
            .Select(q => q.ToUpperInvariant())
            .Distinct()
            .ToList();

        if (quotes.Count == 0)
        {
            throw new InvalidOperationException("At least one quote currency is required.");
        }

        if (quotes.Any(q => q.Length != 3))
        {
            throw new InvalidOperationException("All quote currencies must be three-letter ISO-4217 codes.");
        }

        return _fxRateProvider.GetLatestRatesAsync(baseUpper, quotes, cancellationToken);
    }
}
