using KungFood.Domain.Text;

namespace KungFood.Domain.Calendar;

public static class CalendarFeedRules
{
    public const int WeeksBefore = 4;
    public const int WeeksAfter = 12;
    public const string ContentType = "text/calendar; charset=utf-8";

    public static IssuedCalendarFeed Issue(Guid householdId, DateTimeOffset now) =>
        new(new CalendarFeed(householdId, now), GenerateSecret());

    /// <summary>A new secret, URL-safe and 256 bits long.</summary>
    public static string GenerateSecret() => UrlSafeToken.Generate();

    /// <summary>The SHA-256 of the secret, which is all that is stored. Null for text that cannot be a secret we issued.</summary>
    public static byte[]? HashSecret(string? secret) => UrlSafeToken.HashToken(secret);

    /// <summary>The weeks from four before the one <paramref name="today"/> is in to twelve after it; weeks start on Monday.</summary>
    public static CalendarWindow GetWindow(DateOnly today)
    {
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        return new CalendarWindow(monday.AddDays(-7 * WeeksBefore), monday.AddDays(7 * WeeksAfter));
    }
}
