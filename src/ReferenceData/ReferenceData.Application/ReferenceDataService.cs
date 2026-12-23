namespace BEX.ReferenceData.Application;

using BEX.ReferenceData.Domain;

/// <summary>
/// Implementation of reference data operations using the reference data repository.
/// </summary>
public sealed class ReferenceDataService : IReferenceDataService
{
    private readonly IReferenceDataRepository _referenceDataRepository;

    public ReferenceDataService(IReferenceDataRepository referenceDataRepository)
    {
        _referenceDataRepository = referenceDataRepository;
    }

    public Task<Currency> RegisterCurrencyAsync(
        string isoCode,
        string name,
        int decimalPlaces,
        decimal minorUnitValue,
        CancellationToken cancellationToken = default)
    {
        var currency = new Currency(isoCode, name, decimalPlaces, minorUnitValue);
        _referenceDataRepository.AddCurrency(currency);
        return Task.FromResult(currency);
    }

    public Task<Currency?> GetCurrencyAsync(
        string isoCode,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_referenceDataRepository.GetCurrency(isoCode));
    }

    public Task<IEnumerable<Currency>> GetActiveCurrenciesAsync(
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_referenceDataRepository.GetActiveCurrencies());
    }

    public Task<Instrument> RegisterInstrumentAsync(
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
        CancellationToken cancellationToken = default)
    {
        var instrument = new Instrument(
            instrumentId,
            symbol,
            baseCurrencyIso,
            quoteCurrencyIso,
            type,
            minTradeSize,
            maxTradeSize,
            tickSize,
            venue,
            micCode);

        _referenceDataRepository.AddInstrument(instrument);
        return Task.FromResult(instrument);
    }

    public Task<Instrument?> GetInstrumentAsync(
        string instrumentId,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_referenceDataRepository.GetInstrument(instrumentId));
    }

    public Task<Instrument?> GetInstrumentBySymbolAsync(
        string symbol,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_referenceDataRepository.GetInstrumentBySymbol(symbol));
    }

    public Task<IEnumerable<Instrument>> GetActiveInstrumentsAsync(
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_referenceDataRepository.GetActiveInstruments());
    }

    public Task<Country> RegisterCountryAsync(
        string isoCode,
        string name,
        string continent,
        CancellationToken cancellationToken = default)
    {
        var country = new Country(isoCode, name, continent);
        _referenceDataRepository.AddCountry(country);
        return Task.FromResult(country);
    }

    public Task<Country?> GetCountryAsync(
        string isoCode,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_referenceDataRepository.GetCountry(isoCode));
    }

    public Task<HolidayCalendar> RegisterHolidayCalendarAsync(
        string calendarCode,
        string name,
        string region,
        IEnumerable<DayOfWeek> weekendDays,
        IEnumerable<Holiday> holidays,
        CancellationToken cancellationToken = default)
    {
        var calendar = new HolidayCalendar(
            calendarCode,
            name,
            region,
            weekendDays.ToHashSet(),
            holidays);

        _referenceDataRepository.AddHolidayCalendar(calendar);
        return Task.FromResult(calendar);
    }

    public Task<HolidayCalendar?> GetHolidayCalendarAsync(
        string calendarCode,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_referenceDataRepository.GetHolidayCalendar(calendarCode));
    }

    public Task<bool> IsBusinessDayAsync(
        string calendarCode,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        var calendar = _referenceDataRepository.GetHolidayCalendar(calendarCode);
        return Task.FromResult(calendar?.IsBusinessDay(date) ?? false);
    }
}
