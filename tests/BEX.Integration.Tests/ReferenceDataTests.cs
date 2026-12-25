using BEX.ReferenceData.Application;
using BEX.ReferenceData.Domain;
using BEX.ReferenceData.Infrastructure;

// cspell:ignore EURUSD

namespace BEX.Integration.Tests;

/// <summary>
/// Phase 7.3 tie-in: reference data master (currencies, instruments, countries,
/// settlement holiday calendars) driven through ReferenceDataService against the
/// in-memory reference data store.
/// </summary>
public class ReferenceDataIntegrationTests
{
    private static ReferenceDataService BuildService(out InMemoryReferenceDataRepository repo)
    {
        repo = new InMemoryReferenceDataRepository();
        return new ReferenceDataService(repo);
    }

    [Fact]
    public async Task Currency_Register_And_Query()
    {
        var service = BuildService(out _);

        var usd = await service.RegisterCurrencyAsync(
            "USD", "US Dollar", 2, 0.01m, TestContext.Current.CancellationToken);

        Assert.Equal("USD", usd.IsoCode);
        Assert.Equal("US Dollar", usd.Name);
        Assert.Equal(2, usd.DecimalPlaces);
        Assert.Equal(0.01m, usd.MinorUnitValue);
        Assert.True(usd.IsActive);

        var fetched = await service.GetCurrencyAsync("USD", TestContext.Current.CancellationToken);
        Assert.NotNull(fetched);
        Assert.Equal("USD", fetched.IsoCode);

        // Case-insensitive lookup
        var fetchedLower = await service.GetCurrencyAsync("usd", TestContext.Current.CancellationToken);
        Assert.NotNull(fetchedLower);
        Assert.Equal("USD", fetchedLower.IsoCode);

        var active = (await service.GetActiveCurrenciesAsync(TestContext.Current.CancellationToken)).ToList();
        Assert.Single(active);
    }

    [Fact]
    public async Task Currency_DuplicateRegistration_Throws()
    {
        var service = BuildService(out _);

        await service.RegisterCurrencyAsync("EUR", "Euro", 2, 0.01m, TestContext.Current.CancellationToken);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RegisterCurrencyAsync("EUR", "Euro", 2, 0.01m, TestContext.Current.CancellationToken));
        Assert.Contains("already exists", ex.Message);
    }

    [Fact]
    public async Task Instrument_Register_And_Query_ById_And_Symbol()
    {
        var service = BuildService(out _);

        var eurUsd = await service.RegisterInstrumentAsync(
            "INSTR-001", "EURUSD", "EUR", "USD",
            InstrumentType.FxSpot, 1000m, 10_000_000m, 0.00001m, "EBS", "EBS",
            TestContext.Current.CancellationToken);

        Assert.Equal("EURUSD", eurUsd.Symbol);
        Assert.Equal(InstrumentType.FxSpot, eurUsd.Type);
        Assert.True(eurUsd.IsActive);

        var byId = await service.GetInstrumentAsync("INSTR-001", TestContext.Current.CancellationToken);
        Assert.NotNull(byId);
        Assert.Equal("EURUSD", byId.Symbol);

        var bySymbol = await service.GetInstrumentBySymbolAsync("EURUSD", TestContext.Current.CancellationToken);
        Assert.NotNull(bySymbol);
        Assert.Equal("INSTR-001", bySymbol.InstrumentId);

        // Case-insensitive symbol lookup
        var bySymbolLower = await service.GetInstrumentBySymbolAsync("eurusd", TestContext.Current.CancellationToken);
        Assert.NotNull(bySymbolLower);

        var active = (await service.GetActiveInstrumentsAsync(TestContext.Current.CancellationToken)).ToList();
        Assert.Single(active);
    }

    [Fact]
    public async Task Instrument_DuplicateRegistration_Throws()
    {
        var service = BuildService(out _);

        await service.RegisterInstrumentAsync(
            "INSTR-002", "GBPUSD", "GBP", "USD",
            InstrumentType.FxSpot, 1000m, 10_000_000m, 0.00001m, "EBS", "EBS",
            TestContext.Current.CancellationToken);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RegisterInstrumentAsync(
                "INSTR-002", "GBPUSD", "GBP", "USD",
                InstrumentType.FxSpot, 1000m, 10_000_000m, 0.00001m, "EBS", "EBS",
                TestContext.Current.CancellationToken));
        Assert.Contains("already exists", ex.Message);
    }

    [Fact]
    public async Task Country_Register_And_Query()
    {
        var service = BuildService(out _);

        var us = await service.RegisterCountryAsync(
            "US", "United States", "North America", TestContext.Current.CancellationToken);

        Assert.Equal("US", us.IsoCode);
        Assert.Equal("United States", us.Name);
        Assert.Equal("North America", us.Continent);

        var fetched = await service.GetCountryAsync("US", TestContext.Current.CancellationToken);
        Assert.NotNull(fetched);
        Assert.Equal("United States", fetched.Name);
    }

    [Fact]
    public async Task HolidayCalendar_Register_And_IsBusinessDay()
    {
        var service = BuildService(out _);

        var calendar = await service.RegisterHolidayCalendarAsync(
            "EURUSD",
            "EUR/USD Settlement Calendar",
            "Europe",
            new[] { DayOfWeek.Saturday, DayOfWeek.Sunday },
            new[]
            {
                new Holiday("HOL-001", "EURUSD", new DateOnly(2026, 12, 25), "Christmas Day", "Europe")
            },
            TestContext.Current.CancellationToken);

        Assert.Equal("EURUSD", calendar.CalendarCode);
        Assert.True(calendar.IsBusinessDay(new DateOnly(2026, 12, 24)));
        Assert.False(calendar.IsBusinessDay(new DateOnly(2026, 12, 25))); // holiday
        Assert.False(calendar.IsBusinessDay(new DateOnly(2026, 12, 26))); // weekend
        Assert.False(calendar.IsBusinessDay(new DateOnly(2026, 12, 27))); // weekend

        var isBusinessDay = await service.IsBusinessDayAsync("EURUSD", new DateOnly(2026, 12, 25), TestContext.Current.CancellationToken);
        Assert.False(isBusinessDay);

        var fetched = await service.GetHolidayCalendarAsync("EURUSD", TestContext.Current.CancellationToken);
        Assert.NotNull(fetched);
        Assert.Equal("EUR/USD Settlement Calendar", fetched.Name);
    }

    [Fact]
    public async Task UnknownHolidayCalendar_IsBusinessDay_ReturnsFalse()
    {
        var service = BuildService(out _);

        var isBusinessDay = await service.IsBusinessDayAsync("DOESNOTEXIST", new DateOnly(2026, 12, 25), TestContext.Current.CancellationToken);
        Assert.False(isBusinessDay);
    }
}
