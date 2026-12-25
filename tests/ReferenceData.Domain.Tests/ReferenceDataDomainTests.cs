// cSpell:ignore EURJPY EURUSD GBPUSD

namespace BEX.ReferenceData.Domain.Tests;

public sealed class CurrencyTests
{
    [Fact]
    public void Currency_DefaultValues()
    {
        var currency = new Currency("USD", "US Dollar", 2, 0.01m)
        {
            CreatedAtUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
        };

        Assert.Equal("USD", currency.IsoCode);
        Assert.Equal("US Dollar", currency.Name);
        Assert.Equal(2, currency.DecimalPlaces);
        Assert.Equal(0.01m, currency.MinorUnitValue);
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), currency.CreatedAtUtc);
        Assert.True(currency.IsActive);
    }

    [Fact]
    public void Currency_DefaultCreatedAtUtc_WhenNotSupplied()
    {
        var before = DateTimeOffset.UtcNow;
        var currency = new Currency("EUR", "Euro", 2, 0.01m);
        var after = DateTimeOffset.UtcNow;

        Assert.InRange(currency.CreatedAtUtc, before, after);
        Assert.True(currency.IsActive);
    }

    [Fact]
    public void Currency_Immutability()
    {
        var original = new Currency("JPY", "Japanese Yen", 0, 1m);
        var inactive = original with { IsActive = false };

        Assert.True(original.IsActive);
        Assert.False(inactive.IsActive);
        Assert.NotSame(original, inactive);
    }

    [Fact]
    public void Currency_ValueEquality_DistinguishesCurrencies()
    {
        // cspell:ignore JPY
        var usd = new Currency("USD", "US Dollar", 2, 0.01m) { CreatedAtUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero) };
        var eur = new Currency("EUR", "Euro", 2, 0.01m) { CreatedAtUtc = usd.CreatedAtUtc };

        // Distinct ISO codes → distinct records, even with identical shape.
        Assert.NotEqual(usd, eur);
        // Same fields (same explicit stamp — the auto-stamped default differs per
        // instance and would break value equality) → same record.
        Assert.Equal(usd, new Currency("USD", "US Dollar", 2, 0.01m) { CreatedAtUtc = usd.CreatedAtUtc });
    }
}

public sealed class InstrumentTests
{
    [Fact]
    public void Instrument_DefaultValues()
    {
        var instrument = new Instrument(
            "INSTR-001",
            "EURUSD",
            "EUR",
            "USD",
            InstrumentType.FxSpot,
            1000m,
            10_000_000m,
            0.00001m,
            "EBS",
            "EBS")
        {
            CreatedAtUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
        };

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
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), instrument.CreatedAtUtc);
        Assert.True(instrument.IsActive);
    }

    [Fact]
    public void Instrument_DisplayName_Format()
    {
        var instrument = new Instrument(
            "INSTR-002",
            "GBPUSD",
            "GBP",
            "USD",
            InstrumentType.FxSpot,
            1000m,
            10_000_000m,
            0.00001m,
            "EBS",
            "EBS");

        Assert.Equal("GBP/USD (GBPUSD)", instrument.DisplayName);
    }

    [Fact]
    public void Instrument_Immutability()
    {
        var original = new Instrument(
            "INSTR-003",
            // cSpell:ignore USDJPY
            "USDJPY",
            "USD",
            "JPY",
            InstrumentType.FxSpot,
            1000m,
            10_000_000m,
            0.001m,
            "EBS",
            "EBS");

        var updated = original with { MinTradeSize = 5000m };

        Assert.Equal(1000m, original.MinTradeSize);
        Assert.Equal(5000m, updated.MinTradeSize);
        Assert.NotSame(original, updated);
    }

    [Fact]
    public void InstrumentType_ValuesAreDistinct()
    {
        Assert.NotEqual(InstrumentType.FxSpot, InstrumentType.FxForward);
        Assert.NotEqual(InstrumentType.FxForward, InstrumentType.FxSwap);
        Assert.NotEqual(InstrumentType.FxSwap, InstrumentType.FxOption);
        Assert.NotEqual(InstrumentType.FxOption, InstrumentType.MoneyMarket);
    }
}

public sealed class CountryTests
{
    [Fact]
    public void Country_DefaultValues()
    {
        var country = new Country("US", "United States", "North America")
        {
            CreatedAtUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
        };

        Assert.Equal("US", country.IsoCode);
        Assert.Equal("United States", country.Name);
        Assert.Equal("North America", country.Continent);
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), country.CreatedAtUtc);
    }

    [Fact]
    public void Country_DefaultCreatedAtUtc_WhenNotSupplied()
    {
        var before = DateTimeOffset.UtcNow;
        var country = new Country("GB", "United Kingdom", "Europe");
        var after = DateTimeOffset.UtcNow;

        Assert.InRange(country.CreatedAtUtc, before, after);
    }

    [Fact]
    public void Country_Immutability()
    {
        var original = new Country("CN", "China", "Asia");
        var updated = original with { Name = "People's Republic of China" };

        Assert.Equal("China", original.Name);
        Assert.Equal("People's Republic of China", updated.Name);
        Assert.NotSame(original, updated);
    }
}

public sealed class HolidayTests
{
    [Fact]
    public void Holiday_DefaultValues()
    {
        var holiday = new Holiday("HOL-001", "EURUSD", new DateOnly(2026, 12, 25), "Christmas Day", "Europe")
        {
            CreatedAtUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
        };

        Assert.Equal("HOL-001", holiday.HolidayId);
        Assert.Equal("EURUSD", holiday.CalendarCode);
        Assert.Equal(new DateOnly(2026, 12, 25), holiday.Date);
        Assert.Equal("Christmas Day", holiday.Description);
        Assert.Equal("Europe", holiday.Region);
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), holiday.CreatedAtUtc);
    }

    [Fact]
    public void Holiday_DefaultCreatedAtUtc_WhenNotSupplied()
    {
        var before = DateTimeOffset.UtcNow;
        var holiday = new Holiday("HOL-003", "USDCNY", new DateOnly(2026, 3, 2), "Tet", "Asia");
        var after = DateTimeOffset.UtcNow;

        Assert.InRange(holiday.CreatedAtUtc, before, after);
    }

    [Fact]
    public void Holiday_Immutability()
    {
        var original = new Holiday("HOL-002", "USDCNY", new DateOnly(2026, 2, 17), "Lunar New Year", "Asia");
        var updated = original with { Description = "Spring Festival" };

        Assert.Equal("Lunar New Year", original.Description);
        Assert.Equal("Spring Festival", updated.Description);
        Assert.NotSame(original, updated);
    }
}

public sealed class HolidayCalendarTests
{
    [Fact]
    public void IsBusinessDay_WeekdayNotHoliday_ReturnsTrue()
    {
        var calendar = new HolidayCalendar(
            "EURUSD",
            "EUR/USD Settlement Calendar",
            "Europe",
            new HashSet<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday },
            new List<Holiday>
            {
                new("HOL-001", "EURUSD", new DateOnly(2026, 12, 25), "Christmas Day", "Europe")
            });

        Assert.True(calendar.IsBusinessDay(new DateOnly(2026, 12, 24)));
        Assert.False(calendar.IsBusinessDay(new DateOnly(2026, 12, 25)));
        Assert.False(calendar.IsBusinessDay(new DateOnly(2026, 12, 26)));
        Assert.False(calendar.IsBusinessDay(new DateOnly(2026, 12, 27)));
    }

    [Fact]
    public void IsBusinessDay_Weekend_ReturnsFalse()
    {
        var calendar = new HolidayCalendar(
            "USDCNY",
            "USD/CNY Settlement Calendar",
            "Asia",
            new HashSet<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday },
            Enumerable.Empty<Holiday>());

        // Saturday 2026-01-10
        Assert.False(calendar.IsBusinessDay(new DateOnly(2026, 1, 10)));
        // Sunday 2026-01-11
        Assert.False(calendar.IsBusinessDay(new DateOnly(2026, 1, 11)));
        // Monday 2026-01-12
        Assert.True(calendar.IsBusinessDay(new DateOnly(2026, 1, 12)));
    }

    [Fact]
    public void HolidayCalendar_DefaultCreatedAtUtc_WhenNotSupplied()
    {
        var before = DateTimeOffset.UtcNow;
        var calendar = new HolidayCalendar(
            "EURJPY",
            "EUR/JPY Settlement Calendar",
            "Europe",
            new HashSet<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday },
            Enumerable.Empty<Holiday>());
        var after = DateTimeOffset.UtcNow;

        Assert.InRange(calendar.CreatedAtUtc, before, after);
    }

    [Fact]
    public void HolidayCalendar_Immutability()
    {
        var original = new HolidayCalendar(
            "GBPUSD",
            "GBP/USD Settlement Calendar",
            "Europe",
            new HashSet<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday },
            Enumerable.Empty<Holiday>());

        var updated = original with { Name = "GBP/USD Settlement Calendar (updated)" };

        Assert.Equal("GBP/USD Settlement Calendar", original.Name);
        Assert.Equal("GBP/USD Settlement Calendar (updated)", updated.Name);
        Assert.NotSame(original, updated);
    }
}
