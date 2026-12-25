namespace BEX.ReferenceData.Domain;

/// <summary>
/// An ISO 4217 currency — the reference master for all currencies traded or settled
/// by the platform (e.g. USD, EUR, CNY, JPY, GBP).
/// </summary>
public sealed record Currency(
    string IsoCode,
    string Name,
    int DecimalPlaces,
    decimal MinorUnitValue)
{
    /// <summary>
    /// Stamped with the current UTC time when the caller does not supply one,
    /// so a currency entry is only attributable to the moment it was created.
    /// </summary>
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Whether the currency is currently active for trading and settlement.
    /// </summary>
    public bool IsActive { get; init; } = true;
}

/// <summary>
/// Type of financial instrument supported by the platform.
/// </summary>
public enum InstrumentType
{
    FxSpot,
    FxForward,
    FxSwap,
    FxOption,
    MoneyMarket,
}

/// <summary>
/// A tradeable instrument — the reference master for every symbol that can appear
/// on an order, trade, or settlement instruction (e.g. EUR/USD, USD/CNY, USD/JPY).
/// </summary>
public sealed record Instrument(
    string InstrumentId,
    string Symbol,
    string BaseCurrencyIso,
    string QuoteCurrencyIso,
    InstrumentType Type,
    decimal MinTradeSize,
    decimal MaxTradeSize,
    decimal TickSize,
    string Venue,
    string MicCode)
{
    /// <summary>
    /// Stamped with the current UTC time when the caller does not supply one,
    /// so an instrument entry is only attributable to the moment it was created.
    /// </summary>
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Whether the instrument is currently active for trading.
    /// </summary>
    public bool IsActive { get; init; } = true;

    /// <summary>
    /// Notional displayed as base currency amount × quote currency price.
    /// </summary>
    public string DisplayName => $"{BaseCurrencyIso}/{QuoteCurrencyIso} ({Symbol})";
}

/// <summary>
/// An ISO 3166 country — used for client onboarding, tax jurisdiction, and
/// settlement-party reference data.
/// </summary>
public sealed record Country(
    string IsoCode,
    string Name,
    string Continent)
{
    /// <summary>
    /// Stamped with the current UTC time when the caller does not supply one.
    /// </summary>
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// A single holiday observed by a settlement calendar (e.g. Good Friday,
/// Christmas Day, Lunar New Year). Used by <see cref="HolidayCalendar"/>
/// to roll spot settlement dates over non-business days.
/// </summary>
public sealed record Holiday(
    string HolidayId,
    string CalendarCode,
    DateOnly Date,
    string Description,
    string Region)
{
    /// <summary>
    /// Stamped with the current UTC time when the caller does not supply one.
    /// </summary>
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// A settlement calendar that maps business days for a currency pair or region,
/// including weekend rules and observed holidays. Owned by Reference Data and
/// consumed by Settlement's <see cref="SettlementCalendar"/> once both
/// bounded contexts are wired together.
/// </summary>
public sealed record HolidayCalendar(
    string CalendarCode,
    string Name,
    string Region,
    HashSet<DayOfWeek> WeekendDays,
    IEnumerable<Holiday> Holidays)
{
    /// <summary>
    /// Stamped with the current UTC time when the caller does not supply one.
    /// </summary>
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Whether the given date is a business day in this calendar (not a weekend
    /// and not an observed holiday).
    /// </summary>
    public bool IsBusinessDay(DateOnly date) =>
        !WeekendDays.Contains(date.DayOfWeek) &&
        !Holidays.Any(h => h.Date == date);
}

/// <summary>
/// Repository port for reference data — currencies, instruments, countries, and
/// settlement holiday calendars. Production swaps the in-memory double for a SQL
/// store when the persistence pipeline lands.
/// </summary>
public interface IReferenceDataRepository
{
    /// <summary>
    /// Adds a currency to the reference master.
    /// </summary>
    void AddCurrency(Currency currency);

    /// <summary>
    /// Gets a currency by ISO code (e.g. "USD").
    /// </summary>
    Currency? GetCurrency(string isoCode);

    /// <summary>
    /// Gets all active currencies.
    /// </summary>
    IEnumerable<Currency> GetActiveCurrencies();

    /// <summary>
    /// Adds an instrument to the reference master.
    /// </summary>
    void AddInstrument(Instrument instrument);

    /// <summary>
    /// Gets an instrument by ID.
    /// </summary>
    Instrument? GetInstrument(string instrumentId);

    /// <summary>
    /// Gets an instrument by symbol (e.g. "EUR/USD").
    /// </summary>
    Instrument? GetInstrumentBySymbol(string symbol);

    /// <summary>
    /// Gets all active instruments.
    /// </summary>
    IEnumerable<Instrument> GetActiveInstruments();

    /// <summary>
    /// Adds a country to the reference master.
    /// </summary>
    void AddCountry(Country country);

    /// <summary>
    /// Gets a country by ISO code (e.g. "US").
    /// </summary>
    Country? GetCountry(string isoCode);

    /// <summary>
    /// Adds a holiday calendar.
    /// </summary>
    void AddHolidayCalendar(HolidayCalendar calendar);

    // cSpell:ignore EURUSD
    /// <summary>
    /// Gets a holiday calendar by code (e.g. "EURUSD", "USDCNY").
    /// </summary>
    HolidayCalendar? GetHolidayCalendar(string calendarCode);
}
