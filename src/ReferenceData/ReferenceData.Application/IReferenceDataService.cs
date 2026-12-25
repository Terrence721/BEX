namespace BEX.ReferenceData.Application;

using BEX.ReferenceData.Domain;

/// <summary>
/// Application service for reference data operations — currencies, instruments,
/// countries, and settlement holiday calendars.
/// </summary>
public interface IReferenceDataService
{
    /// <summary>
    /// Registers a new currency in the reference master.
    /// </summary>
    Task<Currency> RegisterCurrencyAsync(
        string isoCode,
        string name,
        int decimalPlaces,
        decimal minorUnitValue,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a currency by ISO code (e.g. "USD").
    /// </summary>
    Task<Currency?> GetCurrencyAsync(
        string isoCode,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all active currencies.
    /// </summary>
    Task<IEnumerable<Currency>> GetActiveCurrenciesAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Registers a new instrument in the reference master.
    /// </summary>
    Task<Instrument> RegisterInstrumentAsync(
        string instrumentId,
        string symbol,
        string baseCurrencyIso,
        string quoteCurrencyIso,
        InstrumentType type,
        decimal minTradeSize,
        decimal maxTradeSize,
        decimal tickSize,
        string venue,
        string micCode,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets an instrument by ID.
    /// </summary>
    Task<Instrument?> GetInstrumentAsync(
        string instrumentId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets an instrument by symbol.
    /// </summary>
    Task<Instrument?> GetInstrumentBySymbolAsync(
        string symbol,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all active instruments.
    /// </summary>
    Task<IEnumerable<Instrument>> GetActiveInstrumentsAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Registers a new country in the reference master.
    /// </summary>
    Task<Country> RegisterCountryAsync(
        string isoCode,
        string name,
        string continent,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a country by ISO code (e.g. "US").
    /// </summary>
    Task<Country?> GetCountryAsync(
        string isoCode,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Registers a new settlement holiday calendar.
    /// </summary>
    Task<HolidayCalendar> RegisterHolidayCalendarAsync(
        string calendarCode,
        string name,
        string region,
        IEnumerable<DayOfWeek> weekendDays,
        IEnumerable<Holiday> holidays,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a holiday calendar by code (e.g. "EUR/USD", "USD/CNY").
    /// </summary>
    Task<HolidayCalendar?> GetHolidayCalendarAsync(
        string calendarCode,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether the given date is a business day in the named calendar.
    /// </summary>
    Task<bool> IsBusinessDayAsync(
        string calendarCode,
        DateOnly date,
        CancellationToken cancellationToken = default);
}
