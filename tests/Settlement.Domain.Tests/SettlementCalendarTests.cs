namespace BEX.Settlement.Domain.Tests;

public sealed class SettlementCalendarTests
{
    [Fact]
    public void SpotSettlementDate_Weekday_IsTwoBusinessDaysOut()
    {
        // Monday 2026-01-05 → Wednesday 2026-01-07
        var monday = new DateTimeOffset(2026, 1, 5, 10, 0, 0, TimeSpan.Zero);

        var settlement = SettlementCalendar.SpotSettlementDate(monday);

        Assert.Equal(new DateTimeOffset(2026, 1, 7, 10, 0, 0, TimeSpan.Zero), settlement);
    }

    [Fact]
    public void SpotSettlementDate_Thursday_RollsOverWeekendToMonday()
    {
        // Thursday 2026-01-08 → Friday (+1) → Monday (+2)
        var thursday = new DateTimeOffset(2026, 1, 8, 10, 0, 0, TimeSpan.Zero);

        var settlement = SettlementCalendar.SpotSettlementDate(thursday);

        Assert.Equal(DayOfWeek.Monday, settlement.DayOfWeek);
        Assert.Equal(new DateTimeOffset(2026, 1, 12, 10, 0, 0, TimeSpan.Zero), settlement);
    }

    [Fact]
    public void AddBusinessDays_Zero_ReturnsSameInstant()
    {
        var from = new DateTimeOffset(2026, 1, 10, 8, 30, 0, TimeSpan.Zero);

        Assert.Equal(from, SettlementCalendar.AddBusinessDays(from, 0));
    }

    [Fact]
    public void AddBusinessDays_Negative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SettlementCalendar.AddBusinessDays(DateTimeOffset.UtcNow, -1));
    }
}
