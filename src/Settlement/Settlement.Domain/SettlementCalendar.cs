namespace BEX.Settlement.Domain;

/// <summary>
/// Settlement-date calendar helpers. Spot FX settles T+2 business days; this
/// MVP helper rolls the trade date forward over weekends only — currency-pair
/// holiday calendars (owned by the Reference Data bounded context) plug in here
/// once that service lands.
/// </summary>
public static class SettlementCalendar
{
    /// <summary>
    /// Standard spot FX settlement lag in business days.
    /// </summary>
    public const int SpotBusinessDays = 2;

    /// <summary>
    /// Returns the T+2 spot settlement date for a trade executed at the given time.
    /// </summary>
    public static DateTimeOffset SpotSettlementDate(DateTimeOffset tradeDateUtc) =>
        AddBusinessDays(tradeDateUtc, SpotBusinessDays);

    /// <summary>
    /// Adds a number of business days (skipping Saturday and Sunday) to a date.
    /// The time-of-day component is preserved.
    /// </summary>
    public static DateTimeOffset AddBusinessDays(DateTimeOffset fromUtc, int businessDays)
    {
        if (businessDays < 0)
            throw new ArgumentOutOfRangeException(nameof(businessDays), "Business-day offset cannot be negative.");

        var date = fromUtc;
        var remaining = businessDays;

        while (remaining > 0)
        {
            date = date.AddDays(1);
            if (date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                remaining--;
        }

        return date;
    }
}
