namespace HousingApp.Application;

public static class SupplyRequestRateLimitPolicy
{
    public const int DailyLimit = 1;
    public const int WeeklyLimit = 2;

    public static SupplyRequestRateLimitWindows GetWindows(DateTimeOffset instant)
    {
        var utc = instant.ToUniversalTime();
        var dayStart = new DateTimeOffset(utc.Year, utc.Month, utc.Day, 0, 0, 0, TimeSpan.Zero);
        var daysSinceMonday = ((int)dayStart.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        var weekStart = dayStart.AddDays(-daysSinceMonday);

        return new SupplyRequestRateLimitWindows(
            dayStart,
            dayStart.AddDays(1),
            weekStart,
            weekStart.AddDays(7));
    }
}

public sealed record SupplyRequestRateLimitWindows(
    DateTimeOffset DayStartUtc,
    DateTimeOffset DayEndUtc,
    DateTimeOffset WeekStartUtc,
    DateTimeOffset WeekEndUtc);
