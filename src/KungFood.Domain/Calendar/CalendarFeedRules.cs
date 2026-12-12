using System.Security.Cryptography;
using System.Text;

namespace KungFood.Domain.Calendar;

public static class CalendarFeedRules
{
    public const int WeeksBefore = 4;
    public const int WeeksAfter = 12;
    public const string ContentType = "text/calendar; charset=utf-8";

    private const int SecretBytes = 32;
    private const int SecretLength = 43;

    public static IssuedCalendarFeed Issue(Guid householdId, DateTimeOffset now) =>
        new(new CalendarFeed(householdId, now), NewSecret());

    /// <summary>A new secret, URL-safe and 256 bits long.</summary>
    public static string NewSecret() =>
        Convert
            .ToBase64String(RandomNumberGenerator.GetBytes(SecretBytes))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    /// <summary>The SHA-256 of the secret, which is all that is stored. Null for text that cannot be a secret we issued.</summary>
    public static byte[]? HashOf(string? secret) =>
        secret is { Length: SecretLength } && secret.All(IsUrlSafe)
            ? SHA256.HashData(Encoding.ASCII.GetBytes(secret))
            : null;

    /// <summary>The weeks from four before the one <paramref name="today"/> is in to twelve after it; weeks start on Monday.</summary>
    public static CalendarWindow WindowOf(DateOnly today)
    {
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        return new CalendarWindow(monday.AddDays(-7 * WeeksBefore), monday.AddDays(7 * WeeksAfter));
    }

    private static bool IsUrlSafe(char c) =>
        c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_';
}
