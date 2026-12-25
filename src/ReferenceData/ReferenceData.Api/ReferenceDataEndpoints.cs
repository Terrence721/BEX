namespace BEX.ReferenceData.Api;

using BEX.ReferenceData.Application;
using BEX.ReferenceData.Domain;

public static class ReferenceDataEndpoints
{
    public static IEndpointRouteBuilder MapReferenceDataEndpoints(this IEndpointRouteBuilder app)
    {
        // Currencies

        app.MapPost("/api/reference-data/currencies", async (RegisterCurrencyRequest dto, IReferenceDataService referenceDataService) =>
        {
            var currency = await referenceDataService.RegisterCurrencyAsync(
                dto.IsoCode,
                dto.Name,
                dto.DecimalPlaces,
                dto.MinorUnitValue);
            return Results.Created($"/api/reference-data/currencies/{currency.IsoCode}", currency);
        })
        .WithName("RegisterCurrency")
        .Produces<Currency>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest);

        app.MapGet("/api/reference-data/currencies/{isoCode}", async (string isoCode, IReferenceDataService referenceDataService) =>
        {
            var currency = await referenceDataService.GetCurrencyAsync(isoCode);
            return currency is null ? Results.NotFound() : Results.Ok(currency);
        })
        .WithName("GetCurrency")
        .Produces<Currency>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        app.MapGet("/api/reference-data/currencies", async (IReferenceDataService referenceDataService) =>
        {
            var currencies = await referenceDataService.GetActiveCurrenciesAsync();
            return Results.Ok(currencies);
        })
        .WithName("GetActiveCurrencies")
        .Produces<IEnumerable<Currency>>(StatusCodes.Status200OK);

        // Instruments

        app.MapPost("/api/reference-data/instruments", async (RegisterInstrumentRequest dto, IReferenceDataService referenceDataService) =>
        {
            var instrument = await referenceDataService.RegisterInstrumentAsync(
                dto.InstrumentId,
                dto.Symbol,
                dto.BaseCurrencyIso,
                dto.QuoteCurrencyIso,
                dto.Type,
                dto.MinTradeSize,
                dto.MaxTradeSize,
                dto.TickSize,
                dto.Venue,
                dto.MicCode);
            return Results.Created($"/api/reference-data/instruments/{instrument.InstrumentId}", instrument);
        })
        .WithName("RegisterInstrument")
        .Produces<Instrument>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest);

        app.MapGet("/api/reference-data/instruments/{instrumentId}", async (string instrumentId, IReferenceDataService referenceDataService) =>
        {
            var instrument = await referenceDataService.GetInstrumentAsync(instrumentId);
            return instrument is null ? Results.NotFound() : Results.Ok(instrument);
        })
        .WithName("GetInstrument")
        .Produces<Instrument>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        app.MapGet("/api/reference-data/instruments/symbol/{symbol}", async (string symbol, IReferenceDataService referenceDataService) =>
        {
            var instrument = await referenceDataService.GetInstrumentBySymbolAsync(symbol);
            return instrument is null ? Results.NotFound() : Results.Ok(instrument);
        })
        .WithName("GetInstrumentBySymbol")
        .Produces<Instrument>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        app.MapGet("/api/reference-data/instruments", async (IReferenceDataService referenceDataService) =>
        {
            var instruments = await referenceDataService.GetActiveInstrumentsAsync();
            return Results.Ok(instruments);
        })
        .WithName("GetActiveInstruments")
        .Produces<IEnumerable<Instrument>>(StatusCodes.Status200OK);

        // Countries

        app.MapPost("/api/reference-data/countries", async (RegisterCountryRequest dto, IReferenceDataService referenceDataService) =>
        {
            var country = await referenceDataService.RegisterCountryAsync(
                dto.IsoCode,
                dto.Name,
                dto.Continent);
            return Results.Created($"/api/reference-data/countries/{country.IsoCode}", country);
        })
        .WithName("RegisterCountry")
        .Produces<Country>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest);

        app.MapGet("/api/reference-data/countries/{isoCode}", async (string isoCode, IReferenceDataService referenceDataService) =>
        {
            var country = await referenceDataService.GetCountryAsync(isoCode);
            return country is null ? Results.NotFound() : Results.Ok(country);
        })
        .WithName("GetCountry")
        .Produces<Country>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // Holiday calendars

        app.MapPost("/api/reference-data/holiday-calendars", async (RegisterHolidayCalendarRequest dto, IReferenceDataService referenceDataService) =>
        {
            var calendar = await referenceDataService.RegisterHolidayCalendarAsync(
                dto.CalendarCode,
                dto.Name,
                dto.Region,
                dto.WeekendDays,
                dto.Holidays.Select(h => new Holiday(
                    h.HolidayId,
                    h.CalendarCode,
                    h.Date,
                    h.Description,
                    h.Region)));
            return Results.Created($"/api/reference-data/holiday-calendars/{calendar.CalendarCode}", calendar);
        })
        .WithName("RegisterHolidayCalendar")
        .Produces<HolidayCalendar>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest);

        app.MapGet("/api/reference-data/holiday-calendars/{calendarCode}", async (string calendarCode, IReferenceDataService referenceDataService) =>
        {
            var calendar = await referenceDataService.GetHolidayCalendarAsync(calendarCode);
            return calendar is null ? Results.NotFound() : Results.Ok(calendar);
        })
        .WithName("GetHolidayCalendar")
        .Produces<HolidayCalendar>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        app.MapGet("/api/reference-data/holiday-calendars/{calendarCode}/business-day/{date}", async (string calendarCode, DateOnly date, IReferenceDataService referenceDataService) =>
        {
            var isBusinessDay = await referenceDataService.IsBusinessDayAsync(calendarCode, date);
            return Results.Ok(new { calendarCode, date, isBusinessDay });
        })
        .WithName("IsBusinessDay")
        .Produces(StatusCodes.Status200OK);

        return app;
    }

    public sealed record RegisterCurrencyRequest(
        string IsoCode,
        string Name,
        int DecimalPlaces,
        decimal MinorUnitValue);

    public sealed record RegisterInstrumentRequest(
        string InstrumentId,
        string Symbol,
        string BaseCurrencyIso,
        string QuoteCurrencyIso,
        InstrumentType Type,
        decimal MinTradeSize,
        decimal MaxTradeSize,
        decimal TickSize,
        string Venue,
        string MicCode);

    public sealed record RegisterCountryRequest(
        string IsoCode,
        string Name,
        string Continent);

    public sealed record RegisterHolidayCalendarRequest(
        string CalendarCode,
        string Name,
        string Region,
        IEnumerable<DayOfWeek> WeekendDays,
        IEnumerable<HolidayRequest> Holidays);

    public sealed record HolidayRequest(
        string HolidayId,
        string CalendarCode,
        DateOnly Date,
        string Description,
        string Region);
}
