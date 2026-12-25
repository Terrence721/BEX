namespace BEX.ReferenceData.Infrastructure;

using BEX.ReferenceData.Domain;

/// <summary>
/// In-memory implementation of IReferenceDataRepository (stands in for the SQL store).
/// Keys are compared case-insensitively so "USD" and "usd" resolve to the same record.
/// Duplicate registration throws, matching the surveillance repository pattern.
/// </summary>
public sealed class InMemoryReferenceDataRepository : IReferenceDataRepository
{
    private readonly Dictionary<string, Currency> _currencies = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Instrument> _instrumentsById = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Instrument> _instrumentsBySymbol = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Country> _countries = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HolidayCalendar> _calendars = new(StringComparer.OrdinalIgnoreCase);

    public void AddCurrency(Currency currency)
    {
        if (_currencies.ContainsKey(currency.IsoCode))
            throw new InvalidOperationException($"Currency '{currency.IsoCode}' already exists.");
        _currencies[currency.IsoCode] = currency;
    }

    public Currency? GetCurrency(string isoCode) =>
        _currencies.TryGetValue(isoCode, out var currency) ? currency : null;

    public IEnumerable<Currency> GetActiveCurrencies() =>
        _currencies.Values.Where(c => c.IsActive);

    public void AddInstrument(Instrument instrument)
    {
        if (_instrumentsById.ContainsKey(instrument.InstrumentId))
            throw new InvalidOperationException($"Instrument '{instrument.InstrumentId}' already exists.");
        if (_instrumentsBySymbol.ContainsKey(instrument.Symbol))
            throw new InvalidOperationException($"Instrument symbol '{instrument.Symbol}' already exists.");
        _instrumentsById[instrument.InstrumentId] = instrument;
        _instrumentsBySymbol[instrument.Symbol] = instrument;
    }

    public Instrument? GetInstrument(string instrumentId) =>
        _instrumentsById.TryGetValue(instrumentId, out var instrument) ? instrument : null;

    public Instrument? GetInstrumentBySymbol(string symbol) =>
        _instrumentsBySymbol.TryGetValue(symbol, out var instrument) ? instrument : null;

    public IEnumerable<Instrument> GetActiveInstruments() =>
        _instrumentsById.Values.Where(i => i.IsActive);

    public void AddCountry(Country country)
    {
        if (_countries.ContainsKey(country.IsoCode))
            throw new InvalidOperationException($"Country '{country.IsoCode}' already exists.");
        _countries[country.IsoCode] = country;
    }

    public Country? GetCountry(string isoCode) =>
        _countries.TryGetValue(isoCode, out var country) ? country : null;

    public void AddHolidayCalendar(HolidayCalendar calendar)
    {
        if (_calendars.ContainsKey(calendar.CalendarCode))
            throw new InvalidOperationException($"Holiday calendar '{calendar.CalendarCode}' already exists.");
        _calendars[calendar.CalendarCode] = calendar;
    }

    public HolidayCalendar? GetHolidayCalendar(string calendarCode) =>
        _calendars.TryGetValue(calendarCode, out var calendar) ? calendar : null;
}
