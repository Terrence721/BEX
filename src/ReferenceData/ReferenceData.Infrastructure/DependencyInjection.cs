namespace BEX.ReferenceData.Infrastructure;

// cSpell:ignore EMEA EURUSD GBPUSD USDJPY

using BEX.ReferenceData.Domain;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering the Reference Data Infrastructure layer services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the Infrastructure layer (in-memory reference data store).
    /// A SQL store replaces the in-memory repository when the persistence pipeline lands.
    /// </summary>
    public static IServiceCollection AddReferenceDataInfrastructure(this IServiceCollection services)
    {
        // Reference data store — a shared, in-memory stand-in until a SQL store replaces the
        // in-memory repository when the persistence pipeline lands. Registered as a singleton
        // (not scoped) so data registered in one request is still visible to the next: a scoped
        // in-memory dictionary would hand every request scope a fresh, empty store, making the
        // dashboard reference-data screens a perpetual "no data". Seeded with the currencies,
        // instruments, countries and a holiday calendar that mirror the SQL seeds so the
        // workbench's client-1 screens show real rows on every screen.
        var referenceDataRepository = new InMemoryReferenceDataRepository();
        referenceDataRepository.AddCurrency(new Currency("EUR", "Euro", 2, 0.01m));
        referenceDataRepository.AddCurrency(new Currency("USD", "US Dollar", 2, 0.01m));
        referenceDataRepository.AddCurrency(new Currency("GBP", "British Pound Sterling", 2, 0.01m));
        referenceDataRepository.AddCurrency(new Currency("JPY", "Japanese Yen", 0, 1m));
        referenceDataRepository.AddInstrument(new Instrument(
            "EURUSD", "EUR/USD", "EUR", "USD", InstrumentType.FxSpot,
            100000m, 100000000m, 0.0001m, "FX", "XXXXXXX"));
        referenceDataRepository.AddInstrument(new Instrument(
            "USDJPY", "USD/JPY", "USD", "JPY", InstrumentType.FxSpot,
            100000m, 100000000m, 0.01m, "FX", "XXXXXXX"));
        referenceDataRepository.AddInstrument(new Instrument(
            "GBPUSD", "GBP/USD", "GBP", "USD", InstrumentType.FxSpot,
            100000m, 100000000m, 0.0001m, "FX", "XXXXXXX"));
        referenceDataRepository.AddCountry(new Country("US", "United States", "North America"));
        referenceDataRepository.AddCountry(new Country("DE", "Germany", "Europe"));
        referenceDataRepository.AddHolidayCalendar(new HolidayCalendar(
            "EURUSD", "EURUSD Settlement Calendar", "EMEA",
            new HashSet<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday },
            new[]
            {
                new Holiday("h-eur-2026-01-01", "EURUSD", new DateOnly(2026, 1, 1), "New Year's Day", "EMEA"),
                new Holiday("h-eur-2026-04-03", "EURUSD", new DateOnly(2026, 4, 3), "Good Friday", "EMEA"),
                new Holiday("h-eur-2026-12-25", "EURUSD", new DateOnly(2026, 12, 25), "Christmas Day", "EMEA"),
            }));
        services.AddSingleton<IReferenceDataRepository>(referenceDataRepository);
        return services;
    }
}
