// cspell:ignore EMEA EURUSD REFQ Refland

extern alias ReferenceDataApiProgram;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BEX.ReferenceData.Domain;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace BEX.Integration.Tests;

/// <summary>
/// End-to-end integration tests for the Reference Data API endpoints:
/// register/query currencies, instruments, countries, and settlement
/// holiday calendars, plus the business-day decision endpoint.
/// Spins up the actual Minimal API host and tests HTTP request/response
/// round-trips. No Cloud SQL dependency — the reference data repository is
/// replaced with the in-memory store registered as a singleton so data
/// persists across requests.
/// </summary>
public class ReferenceDataApiEndpointTests : IClassFixture<ReferenceDataApiWebApplicationFactory>
{
    private readonly ReferenceDataApiWebApplicationFactory _factory;
    private readonly HttpClient _client;

    // ASP.NET serializes enums as strings ("FxSpot"/"Saturday") and JSON in
    // camelCase, so client-side deserialization must be case-insensitive and
    // understand string enums.
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public ReferenceDataApiEndpointTests(ReferenceDataApiWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private sealed record ErrorResponse { public string Error { get; init; } = string.Empty; }

    private async Task<HttpResponseMessage> RegisterCurrencyAsync(
        string isoCode,
        string name,
        int decimalPlaces,
        decimal minorUnitValue)
    {
        var dto = new { IsoCode = isoCode, Name = name, DecimalPlaces = decimalPlaces, MinorUnitValue = minorUnitValue };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");
        return await _client.PostAsync("/api/reference-data/currencies", content, TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> RegisterInstrumentAsync(
        string instrumentId,
        string symbol,
        InstrumentType type)
    {
        var dto = new
        {
            InstrumentId = instrumentId,
            Symbol = symbol,
            BaseCurrencyIso = "EUR",
            QuoteCurrencyIso = "USD",
            Type = type.ToString(),
            MinTradeSize = 1_000m,
            MaxTradeSize = 100_000_000m,
            TickSize = 0.0001m,
            Venue = "FX-REF-EX",
            MicCode = "REFQ"
        };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");
        return await _client.PostAsync("/api/reference-data/instruments", content, TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> RegisterCountryAsync(string isoCode, string name, string continent)
    {
        var dto = new { IsoCode = isoCode, Name = name, Continent = continent };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");
        return await _client.PostAsync("/api/reference-data/countries", content, TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> RegisterHolidayCalendarAsync(string calendarCode)
    {
        var dto = new
        {
            CalendarCode = calendarCode,
            Name = "Ref test calendar",
            Region = "EMEA",
            // Weekend days travel as strings on the wire (string-enum format).
            WeekendDays = new[] { "Saturday", "Sunday" },
            // 2026-12-25 is a Friday, so it must be a *holiday* to distinguish
            // the holiday rule from the weekend rule in the business-day check.
            Holidays = new[]
            {
                new
                {
                    HolidayId = $"{calendarCode}-xmas",
                    CalendarCode = calendarCode,
                    Date = new DateOnly(2026, 12, 25),
                    Description = "Christmas",
                    Region = "EMEA"
                }
            }
        };
        var content = new StringContent(JsonSerializer.Serialize(dto), Encoding.UTF8, "application/json");
        return await _client.PostAsync("/api/reference-data/holiday-calendars", content, TestContext.Current.CancellationToken);
    }

    private sealed record BusinessDayResponse { public bool IsBusinessDay { get; init; } }

    private async Task<bool> QueryBusinessDayAsync(string calendarCode, DateOnly date)
    {
        var response = await _client.GetAsync(
            $"/api/reference-data/holiday-calendars/{calendarCode}/business-day/{date:yyyy-MM-dd}",
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<BusinessDayResponse>(_jsonOptions, TestContext.Current.CancellationToken);
        return body!.IsBusinessDay;
    }

    // ---- Currencies ----

    [Fact]
    public async Task RegisterCurrencyEndpoint_ReturnsCreatedCurrency()
    {
        // Act
        var response = await RegisterCurrencyAsync("ref-cur-1", "Ref Dollar", 2, 0.01m);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var currency = await response.Content.ReadFromJsonAsync<Currency>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(currency);
        Assert.Equal("ref-cur-1", currency.IsoCode);
        Assert.Equal("Ref Dollar", currency.Name);
        Assert.Equal(2, currency.DecimalPlaces);
        Assert.Equal(0.01m, currency.MinorUnitValue);
        Assert.True(currency.IsActive);
    }

    [Fact]
    public async Task GetCurrencyEndpoint_ReturnsRegisteredCurrency()
    {
        // Arrange
        await RegisterCurrencyAsync("ref-cur-2", "Ref Euro", 2, 0.01m);

        // Act
        var response = await _client.GetAsync("/api/reference-data/currencies/ref-cur-2", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var currency = await response.Content.ReadFromJsonAsync<Currency>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(currency);
        Assert.Equal("ref-cur-2", currency.IsoCode);
    }

    [Fact]
    public async Task GetActiveCurrenciesEndpoint_ContainsRegisteredCurrency()
    {
        // Arrange
        await RegisterCurrencyAsync("ref-cur-3", "Ref Yen", 0, 1m);

        // Act
        var response = await _client.GetAsync("/api/reference-data/currencies", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var currencies = await response.Content.ReadFromJsonAsync<List<Currency>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(currencies);
        Assert.Contains(currencies, c => c.IsoCode == "ref-cur-3");
    }

    [Fact]
    public async Task GetCurrencyEndpoint_UnknownCurrency_ReturnsNotFound()
    {
        // Act
        var response = await _client.GetAsync("/api/reference-data/currencies/does-not-exist", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RegisterCurrencyEndpoint_DuplicateCurrency_ReturnsBadRequest()
    {
        // Arrange + Act
        Assert.Equal(HttpStatusCode.Created, (await RegisterCurrencyAsync("ref-cur-4", "Ref Pound", 2, 0.01m)).StatusCode);
        var duplicate = await RegisterCurrencyAsync("ref-cur-4", "Ref Pound Again", 2, 0.01m);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        var error = await duplicate.Content.ReadFromJsonAsync<ErrorResponse>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(error);
        Assert.Contains("ref-cur-4", error.Error);
    }

    // ---- Instruments ----

    [Fact]
    public async Task RegisterInstrumentEndpoint_ReturnsCreatedInstrument()
    {
        // Act
        var response = await RegisterInstrumentAsync("ref-inst-1", "ref-sym-1", InstrumentType.FxSpot);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var instrument = await response.Content.ReadFromJsonAsync<Instrument>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(instrument);
        Assert.Equal("ref-inst-1", instrument.InstrumentId);
        Assert.Equal("ref-sym-1", instrument.Symbol);
        Assert.Equal(InstrumentType.FxSpot, instrument.Type);
        Assert.True(instrument.IsActive);
    }

    [Fact]
    public async Task GetInstrumentEndpoint_ReturnsInstrumentByIdAndSymbol()
    {
        // Arrange
        await RegisterInstrumentAsync("ref-inst-2", "ref-sym-2", InstrumentType.FxForward);

        // Act + Assert — by id
        var byId = await _client.GetAsync("/api/reference-data/instruments/ref-inst-2", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, byId.StatusCode);
        var instrument = await byId.Content.ReadFromJsonAsync<Instrument>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(instrument);
        Assert.Equal("ref-inst-2", instrument.InstrumentId);

        // by symbol
        var bySymbol = await _client.GetAsync("/api/reference-data/instruments/symbol/ref-sym-2", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, bySymbol.StatusCode);
        var instrumentBySymbol = await bySymbol.Content.ReadFromJsonAsync<Instrument>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(instrumentBySymbol);
        Assert.Equal("ref-inst-2", instrumentBySymbol.InstrumentId);
    }

    [Fact]
    public async Task GetActiveInstrumentsEndpoint_ContainsRegisteredInstrument()
    {
        // Arrange
        await RegisterInstrumentAsync("ref-inst-3", "ref-sym-3", InstrumentType.MoneyMarket);

        // Act
        var response = await _client.GetAsync("/api/reference-data/instruments", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var instruments = await response.Content.ReadFromJsonAsync<List<Instrument>>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(instruments);
        Assert.Contains(instruments, i => i.InstrumentId == "ref-inst-3");
    }

    [Fact]
    public async Task GetInstrumentEndpoint_UnknownInstrument_ReturnsNotFound()
    {
        // Act
        var byId = await _client.GetAsync("/api/reference-data/instruments/does-not-exist", TestContext.Current.CancellationToken);
        var bySymbol = await _client.GetAsync("/api/reference-data/instruments/symbol/does-not-exist", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, byId.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, bySymbol.StatusCode);
    }

    [Fact]
    public async Task RegisterInstrumentEndpoint_DuplicateId_ReturnsBadRequest()
    {
        // Arrange + Act
        Assert.Equal(HttpStatusCode.Created, (await RegisterInstrumentAsync("ref-inst-4", "ref-sym-4", InstrumentType.FxSpot)).StatusCode);
        var duplicate = await RegisterInstrumentAsync("ref-inst-4", "ref-sym-4", InstrumentType.FxSpot);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        var error = await duplicate.Content.ReadFromJsonAsync<ErrorResponse>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(error);
        Assert.Contains("ref-inst-4", error.Error);
    }

    [Fact]
    public async Task RegisterInstrumentEndpoint_DuplicateSymbol_ReturnsBadRequest()
    {
        // Arrange + Act — new id, same symbol already registered
        Assert.Equal(HttpStatusCode.Created, (await RegisterInstrumentAsync("ref-inst-5", "ref-sym-5", InstrumentType.FxSpot)).StatusCode);
        var duplicate = await RegisterInstrumentAsync("ref-inst-5-distinct", "ref-sym-5", InstrumentType.FxSpot);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        var error = await duplicate.Content.ReadFromJsonAsync<ErrorResponse>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(error);
        Assert.Contains("ref-sym-5", error.Error);
    }

    // ---- Countries ----

    [Fact]
    public async Task RegisterCountryEndpoint_ReturnsCreatedCountry()
    {
        // Act
        var response = await RegisterCountryAsync("ref-country-1", "Refland", "Europe");

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var country = await response.Content.ReadFromJsonAsync<Country>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(country);
        Assert.Equal("ref-country-1", country.IsoCode);
        Assert.Equal("Refland", country.Name);
        Assert.Equal("Europe", country.Continent);
    }

    [Fact]
    public async Task GetCountryEndpoint_ReturnsRegisteredCountry()
    {
        // Arrange
        await RegisterCountryAsync("ref-country-2", "Refland Two", "Asia");

        // Act
        var response = await _client.GetAsync("/api/reference-data/countries/ref-country-2", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var country = await response.Content.ReadFromJsonAsync<Country>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(country);
        Assert.Equal("ref-country-2", country.IsoCode);
    }

    [Fact]
    public async Task GetCountryEndpoint_UnknownCountry_ReturnsNotFound()
    {
        // Act
        var response = await _client.GetAsync("/api/reference-data/countries/does-not-exist", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RegisterCountryEndpoint_DuplicateCountry_ReturnsBadRequest()
    {
        // Arrange + Act
        Assert.Equal(HttpStatusCode.Created, (await RegisterCountryAsync("ref-country-3", "Refland Three", "Africa")).StatusCode);
        var duplicate = await RegisterCountryAsync("ref-country-3", "Refland Three", "Africa");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        var error = await duplicate.Content.ReadFromJsonAsync<ErrorResponse>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(error);
        Assert.Contains("ref-country-3", error.Error);
    }

    // ---- Holiday calendars + business-day decision ----

    [Fact]
    public async Task RegisterHolidayCalendarEndpoint_ReturnsCreatedCalendar()
    {
        // Act
        var response = await RegisterHolidayCalendarAsync("ref-cal-1");

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var calendar = await response.Content.ReadFromJsonAsync<HolidayCalendar>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(calendar);
        Assert.Equal("ref-cal-1", calendar.CalendarCode);
        Assert.Contains(DayOfWeek.Saturday, calendar.WeekendDays);
    }

    [Fact]
    public async Task GetHolidayCalendarEndpoint_ReturnsRegisteredCalendar()
    {
        // Arrange
        await RegisterHolidayCalendarAsync("ref-cal-2");

        // Act
        var response = await _client.GetAsync("/api/reference-data/holiday-calendars/ref-cal-2", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var calendar = await response.Content.ReadFromJsonAsync<HolidayCalendar>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(calendar);
        Assert.Equal("ref-cal-2", calendar.CalendarCode);
    }

    [Fact]
    public async Task GetHolidayCalendarEndpoint_UnknownCalendar_ReturnsNotFound()
    {
        // Act
        var response = await _client.GetAsync("/api/reference-data/holiday-calendars/does-not-exist", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RegisterHolidayCalendarEndpoint_DuplicateCalendar_ReturnsBadRequest()
    {
        // Arrange + Act
        Assert.Equal(HttpStatusCode.Created, (await RegisterHolidayCalendarAsync("ref-cal-3")).StatusCode);
        var duplicate = await RegisterHolidayCalendarAsync("ref-cal-3");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        var error = await duplicate.Content.ReadFromJsonAsync<ErrorResponse>(_jsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(error);
        Assert.Contains("ref-cal-3", error.Error);
    }

    [Fact]
    public async Task IsBusinessDayEndpoint_Weekday_NotHoliday_IsBusinessDay()
    {
        // Arrange — 2026-12-21 is a Monday, not in the weekend/holiday sets
        await RegisterHolidayCalendarAsync("ref-cal-4");

        // Act
        var isBusinessDay = await QueryBusinessDayAsync("ref-cal-4", new DateOnly(2026, 12, 21));

        // Assert
        Assert.True(isBusinessDay);
    }

    [Fact]
    public async Task IsBusinessDayEndpoint_ObservedHoliday_IsNotBusinessDay()
    {
        // Arrange — 2026-12-25 is a Friday registered as a holiday
        await RegisterHolidayCalendarAsync("ref-cal-5");

        // Act
        var isBusinessDay = await QueryBusinessDayAsync("ref-cal-5", new DateOnly(2026, 12, 25));

        // Assert
        Assert.False(isBusinessDay);
    }

    [Fact]
    public async Task IsBusinessDayEndpoint_WeekendDay_IsNotBusinessDay()
    {
        // Arrange — 2026-12-20 is a Sunday
        await RegisterHolidayCalendarAsync("ref-cal-6");

        // Act
        var isBusinessDay = await QueryBusinessDayAsync("ref-cal-6", new DateOnly(2026, 12, 20));

        // Assert
        Assert.False(isBusinessDay);
    }

    [Fact]
    public async Task IsBusinessDayEndpoint_UnknownCalendar_ReturnsFalse()
    {
        // Act — unknown calendar still resolves 200, but "no calendar" means no
        // business day (service falls back to false).
        var isBusinessDay = await QueryBusinessDayAsync("does-not-exist", new DateOnly(2026, 12, 21));

        // Assert
        Assert.False(isBusinessDay);
    }
}

/// <summary>
/// Custom WebApplicationFactory that spins up the Reference Data Minimal API
/// host using the same Program.cs entry point. The reference data repository is
/// replaced with the in-memory store registered as a singleton so data persists
/// across POST→GET requests within a test.
/// </summary>
public class ReferenceDataApiWebApplicationFactory : WebApplicationFactory<ReferenceDataApiProgram::Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            // Singleton so the in-memory data persists across the multiple
            // HTTP requests within one test (POST → GET).
            services.AddSingleton<IReferenceDataRepository>(new BEX.ReferenceData.Infrastructure.InMemoryReferenceDataRepository());
        });
    }
}
