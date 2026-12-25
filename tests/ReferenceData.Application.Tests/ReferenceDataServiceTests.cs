// cspell:ignore EURUSD GBPUSD USDJPY USDCNY EURJPY GBPJPY

using BEX.ReferenceData.Application;
using BEX.ReferenceData.Domain;
using BEX.ReferenceData.Infrastructure;

namespace BEX.ReferenceData.Application.Tests;

public sealed class ReferenceDataServiceTests
{
    [Fact]
    public async Task RegisterCurrency_ValidInput_CreatesAndStoresCurrency()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        // Act
        var currency = await service.RegisterCurrencyAsync(
            "USD", "US Dollar", 2, 0.01m, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("USD", currency.IsoCode);
        Assert.Equal("US Dollar", currency.Name);
        Assert.Equal(2, currency.DecimalPlaces);
        Assert.Equal(0.01m, currency.MinorUnitValue);
        Assert.True(currency.IsActive);
        Assert.Equal(DateTimeOffset.UtcNow.Date, currency.CreatedAtUtc.Date);

        var stored = repo.GetCurrency("USD");
        Assert.NotNull(stored);
        Assert.Equal("USD", stored.IsoCode);
    }

    [Fact]
    public async Task RegisterCurrency_DuplicateIsoCode_Throws()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        await service.RegisterCurrencyAsync(
            "EUR", "Euro", 2, 0.01m, cancellationToken: TestContext.Current.CancellationToken);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RegisterCurrencyAsync(
                "EUR", "Euro Zone", 2, 0.01m,
                cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("already exists", ex.Message);
    }

    [Fact]
    public async Task GetCurrency_ExistingCurrency_ReturnsCurrency()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        await service.RegisterCurrencyAsync(
            "JPY", "Japanese Yen", 0, 1m, cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var currency = await service.GetCurrencyAsync("JPY", TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(currency);
        Assert.Equal("JPY", currency.IsoCode);
        Assert.Equal("Japanese Yen", currency.Name);
    }

    [Fact]
    public async Task GetCurrency_NonExistentCurrency_ReturnsNull()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        // Act
        var currency = await service.GetCurrencyAsync("ZZZ", TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(currency);
    }

    [Fact]
    public async Task GetActiveCurrencies_ReturnsOnlyActiveCurrencies()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        await service.RegisterCurrencyAsync("USD", "US Dollar", 2, 0.01m, cancellationToken: TestContext.Current.CancellationToken);
        await service.RegisterCurrencyAsync("EUR", "Euro", 2, 0.01m, cancellationToken: TestContext.Current.CancellationToken);
        await service.RegisterCurrencyAsync("CNY", "Chinese Yuan", 2, 0.01m, cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var active = await service.GetActiveCurrenciesAsync(TestContext.Current.CancellationToken);

        // Assert - materialize to avoid deferred enumeration pitfalls
        var activeList = active.ToList();
        Assert.Equal(3, activeList.Count);
        Assert.All(activeList, c => Assert.True(c.IsActive));
    }

    [Fact]
    public async Task RegisterInstrument_ValidInput_CreatesAndStoresInstrument()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        // Act
        var instrument = await service.RegisterInstrumentAsync(
            "INSTR-001", "EURUSD", "EUR", "USD",
            InstrumentType.FxSpot, 1000m, 10_000_000m, 0.00001m,
            "EBS", "EBS", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("INSTR-001", instrument.InstrumentId);
        Assert.Equal("EURUSD", instrument.Symbol);
        Assert.Equal("EUR", instrument.BaseCurrencyIso);
        Assert.Equal("USD", instrument.QuoteCurrencyIso);
        Assert.Equal(InstrumentType.FxSpot, instrument.Type);
        Assert.Equal(1000m, instrument.MinTradeSize);
        Assert.Equal(10_000_000m, instrument.MaxTradeSize);
        Assert.Equal(0.00001m, instrument.TickSize);
        Assert.Equal("EBS", instrument.Venue);
        Assert.Equal("EBS", instrument.MicCode);
        Assert.True(instrument.IsActive);
        Assert.Equal("EUR/USD (EURUSD)", instrument.DisplayName);

        var stored = repo.GetInstrument("INSTR-001");
        Assert.NotNull(stored);
        Assert.Equal("INSTR-001", stored.InstrumentId);
    }

    [Fact]
    public async Task RegisterInstrument_DuplicateInstrumentId_Throws()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        await service.RegisterInstrumentAsync(
            "INSTR-001", "EURUSD", "EUR", "USD",
            InstrumentType.FxSpot, 1000m, 10_000_000m, 0.00001m,
            "EBS", "EBS", cancellationToken: TestContext.Current.CancellationToken);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RegisterInstrumentAsync(
                "INSTR-001", "GBPUSD", "GBP", "USD",
                InstrumentType.FxSpot, 1000m, 10_000_000m, 0.00001m,
                "EBS", "EBS", cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("already exists", ex.Message);
    }

    [Fact]
    public async Task RegisterInstrument_DuplicateSymbol_Throws()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        await service.RegisterInstrumentAsync(
            "INSTR-001", "EURUSD", "EUR", "USD",
            InstrumentType.FxSpot, 1000m, 10_000_000m, 0.00001m,
            "EBS", "EBS", cancellationToken: TestContext.Current.CancellationToken);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RegisterInstrumentAsync(
                "INSTR-002", "EURUSD", "GBP", "USD",
                InstrumentType.FxSpot, 1000m, 10_000_000m, 0.00001m,
                "EBS", "EBS", cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("symbol", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetInstrument_ExistingInstrument_ReturnsInstrument()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        await service.RegisterInstrumentAsync(
            "INSTR-002", "GBPUSD", "GBP", "USD",
            InstrumentType.FxSpot, 1000m, 10_000_000m, 0.00001m,
            "EBS", "EBS", cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var instrument = await service.GetInstrumentAsync("INSTR-002", TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(instrument);
        Assert.Equal("INSTR-002", instrument.InstrumentId);
        Assert.Equal("GBPUSD", instrument.Symbol);
    }

    [Fact]
    public async Task GetInstrument_NonExistentInstrument_ReturnsNull()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        // Act
        var instrument = await service.GetInstrumentAsync("DOES-NOT-EXIST", TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(instrument);
    }

    [Fact]
    public async Task GetInstrumentBySymbol_ExistingSymbol_ReturnsInstrument()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        await service.RegisterInstrumentAsync(
            "INSTR-003", "USDJPY", "USD", "JPY",
            InstrumentType.FxSpot, 1000m, 10_000_000m, 0.001m,
            "EBS", "EBS", cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var instrument = await service.GetInstrumentBySymbolAsync("USDJPY", TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(instrument);
        Assert.Equal("INSTR-003", instrument.InstrumentId);
        Assert.Equal("USDJPY", instrument.Symbol);
    }

    [Fact]
    public async Task GetInstrumentBySymbol_NonExistentSymbol_ReturnsNull()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        // Act
        var instrument = await service.GetInstrumentBySymbolAsync("NOTFOUND", TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(instrument);
    }

    [Fact]
    public async Task GetActiveInstruments_ReturnsOnlyActiveInstruments()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        await service.RegisterInstrumentAsync(
            "INSTR-001", "EURUSD", "EUR", "USD",
            InstrumentType.FxSpot, 1000m, 10_000_000m, 0.00001m, "EBS", "EBS",
            cancellationToken: TestContext.Current.CancellationToken);
        await service.RegisterInstrumentAsync(
            "INSTR-002", "GBPUSD", "GBP", "USD",
            InstrumentType.FxSpot, 1000m, 10_000_000m, 0.00001m, "EBS", "EBS",
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var active = await service.GetActiveInstrumentsAsync(TestContext.Current.CancellationToken);

        // Assert - materialize to avoid deferred enumeration pitfalls
        var activeList = active.ToList();
        Assert.Equal(2, activeList.Count);
        Assert.All(activeList, i => Assert.True(i.IsActive));
    }

    [Fact]
    public async Task RegisterCountry_ValidInput_CreatesAndStoresCountry()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        // Act
        var country = await service.RegisterCountryAsync(
            "US", "United States", "North America", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("US", country.IsoCode);
        Assert.Equal("United States", country.Name);
        Assert.Equal("North America", country.Continent);
        Assert.Equal(DateTimeOffset.UtcNow.Date, country.CreatedAtUtc.Date);

        var stored = repo.GetCountry("US");
        Assert.NotNull(stored);
        Assert.Equal("US", stored.IsoCode);
    }

    [Fact]
    public async Task RegisterCountry_DuplicateIsoCode_Throws()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        await service.RegisterCountryAsync(
            "GB", "United Kingdom", "Europe", cancellationToken: TestContext.Current.CancellationToken);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RegisterCountryAsync(
                "GB", "Great Britain", "Europe",
                cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("already exists", ex.Message);
    }

    [Fact]
    public async Task GetCountry_ExistingCountry_ReturnsCountry()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        await service.RegisterCountryAsync(
            "CN", "China", "Asia", cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var country = await service.GetCountryAsync("CN", TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(country);
        Assert.Equal("CN", country.IsoCode);
        Assert.Equal("China", country.Name);
    }

    [Fact]
    public async Task GetCountry_NonExistentCountry_ReturnsNull()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        // Act
        var country = await service.GetCountryAsync("ZZ", TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(country);
    }

    [Fact]
    public async Task RegisterHolidayCalendar_ValidInput_CreatesAndStoresCalendar()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        var holidays = new List<Holiday>
        {
            new("HOL-001", "EURUSD", new DateOnly(2026, 12, 25), "Christmas Day", "Europe")
        };

        // Act
        var calendar = await service.RegisterHolidayCalendarAsync(
            "EURUSD", "EUR/USD Settlement Calendar", "Europe",
            new HashSet<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday },
            holidays, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("EURUSD", calendar.CalendarCode);
        Assert.Equal("EUR/USD Settlement Calendar", calendar.Name);
        Assert.Equal("Europe", calendar.Region);
        Assert.Contains(DayOfWeek.Saturday, calendar.WeekendDays);
        Assert.Contains(DayOfWeek.Sunday, calendar.WeekendDays);
        Assert.Single(calendar.Holidays);

        var stored = repo.GetHolidayCalendar("EURUSD");
        Assert.NotNull(stored);
        Assert.Equal("EURUSD", stored.CalendarCode);
    }

    [Fact]
    public async Task RegisterHolidayCalendar_DuplicateCalendarCode_Throws()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        await service.RegisterHolidayCalendarAsync(
            "USDCNY", "USD/CNY Settlement Calendar", "Asia",
            new HashSet<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday },
            Enumerable.Empty<Holiday>(), cancellationToken: TestContext.Current.CancellationToken);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RegisterHolidayCalendarAsync(
                "USDCNY", "USD/CNY Settlement Calendar (dup)", "Asia",
                new HashSet<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday },
                Enumerable.Empty<Holiday>(), cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("already exists", ex.Message);
    }

    [Fact]
    public async Task GetHolidayCalendar_ExistingCalendar_ReturnsCalendar()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        await service.RegisterHolidayCalendarAsync(
            "EURJPY", "EUR/JPY Settlement Calendar", "Europe",
            new HashSet<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday },
            Enumerable.Empty<Holiday>(), cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var calendar = await service.GetHolidayCalendarAsync("EURJPY", TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(calendar);
        Assert.Equal("EURJPY", calendar.CalendarCode);
        Assert.Equal("EUR/JPY Settlement Calendar", calendar.Name);
    }

    [Fact]
    public async Task GetHolidayCalendar_NonExistentCalendar_ReturnsNull()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        // Act
        var calendar = await service.GetHolidayCalendarAsync("DOES-NOT-EXIST", TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(calendar);
    }

    [Fact]
    public async Task IsBusinessDay_WeekdayNotHoliday_ReturnsTrue()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        await service.RegisterHolidayCalendarAsync(
            "EURUSD", "EUR/USD Settlement Calendar", "Europe",
            new HashSet<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday },
            new List<Holiday>
            {
                new("HOL-001", "EURUSD", new DateOnly(2026, 12, 25), "Christmas Day", "Europe")
            },
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var thursday = await service.IsBusinessDayAsync("EURUSD", new DateOnly(2026, 12, 24), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(thursday);
    }

    [Fact]
    public async Task IsBusinessDay_Holiday_ReturnsFalse()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        await service.RegisterHolidayCalendarAsync(
            "EURUSD", "EUR/USD Settlement Calendar", "Europe",
            new HashSet<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday },
            new List<Holiday>
            {
                new("HOL-001", "EURUSD", new DateOnly(2026, 12, 25), "Christmas Day", "Europe")
            },
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var christmas = await service.IsBusinessDayAsync("EURUSD", new DateOnly(2026, 12, 25), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(christmas);
    }

    [Fact]
    public async Task IsBusinessDay_Weekend_ReturnsFalse()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        await service.RegisterHolidayCalendarAsync(
            "USDCNY", "USD/CNY Settlement Calendar", "Asia",
            new HashSet<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday },
            Enumerable.Empty<Holiday>(),
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var saturday = await service.IsBusinessDayAsync("USDCNY", new DateOnly(2026, 1, 10), TestContext.Current.CancellationToken);
        var sunday = await service.IsBusinessDayAsync("USDCNY", new DateOnly(2026, 1, 11), TestContext.Current.CancellationToken);
        var monday = await service.IsBusinessDayAsync("USDCNY", new DateOnly(2026, 1, 12), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(saturday);
        Assert.False(sunday);
        Assert.True(monday);
    }

    [Fact]
    public async Task IsBusinessDay_NonExistentCalendar_ReturnsFalse()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        // Act
        var result = await service.IsBusinessDayAsync("DOES-NOT-EXIST", new DateOnly(2026, 1, 12), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task ServiceRepositoryIntegration_CompleteLifecycle()
    {
        // Arrange
        var repo = new InMemoryReferenceDataRepository();
        var service = new ReferenceDataService(repo);

        // Act - Currency lifecycle
        var currency = await service.RegisterCurrencyAsync(
            "USD", "US Dollar", 2, 0.01m, TestContext.Current.CancellationToken);
        var fetchedCurrency = await service.GetCurrencyAsync("USD", TestContext.Current.CancellationToken);
        var activeCurrencies = (await service.GetActiveCurrenciesAsync(TestContext.Current.CancellationToken)).ToList();

        // Instrument lifecycle
        var instrument = await service.RegisterInstrumentAsync(
            "INSTR-001", "EURUSD", "EUR", "USD",
            InstrumentType.FxSpot, 1000m, 10_000_000m, 0.00001m, "EBS", "EBS",
            TestContext.Current.CancellationToken);
        var fetchedInstrument = await service.GetInstrumentAsync("INSTR-001", TestContext.Current.CancellationToken);
        var fetchedBySymbol = await service.GetInstrumentBySymbolAsync("EURUSD", TestContext.Current.CancellationToken);
        var activeInstruments = (await service.GetActiveInstrumentsAsync(TestContext.Current.CancellationToken)).ToList();

        // Country lifecycle
        var country = await service.RegisterCountryAsync(
            "US", "United States", "North America", TestContext.Current.CancellationToken);
        var fetchedCountry = await service.GetCountryAsync("US", TestContext.Current.CancellationToken);

        // Holiday calendar lifecycle
        var calendar = await service.RegisterHolidayCalendarAsync(
            "EURUSD", "EUR/USD Settlement Calendar", "Europe",
            new HashSet<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday },
            new List<Holiday>
            {
                new("HOL-001", "EURUSD", new DateOnly(2026, 12, 25), "Christmas Day", "Europe")
            },
            TestContext.Current.CancellationToken);
        var fetchedCalendar = await service.GetHolidayCalendarAsync("EURUSD", TestContext.Current.CancellationToken);
        var isBusinessDay = await service.IsBusinessDayAsync("EURUSD", new DateOnly(2026, 12, 24), TestContext.Current.CancellationToken);
        var isHoliday = await service.IsBusinessDayAsync("EURUSD", new DateOnly(2026, 12, 25), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("USD", currency.IsoCode);
        Assert.NotNull(fetchedCurrency);
        Assert.Single(activeCurrencies);

        Assert.Equal("INSTR-001", instrument.InstrumentId);
        Assert.NotNull(fetchedInstrument);
        Assert.NotNull(fetchedBySymbol);
        Assert.Single(activeInstruments);

        Assert.Equal("US", country.IsoCode);
        Assert.NotNull(fetchedCountry);

        Assert.Equal("EURUSD", calendar.CalendarCode);
        Assert.NotNull(fetchedCalendar);
        Assert.True(isBusinessDay);
        Assert.False(isHoliday);
    }
}
