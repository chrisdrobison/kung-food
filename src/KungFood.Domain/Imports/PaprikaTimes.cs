using System.Globalization;
using System.Text.RegularExpressions;

namespace KungFood.Domain.Imports;

/// <summary>Reads the free-text times of a Paprika recipe ("45 min", "1 hr 30 mins", "1:30", "2 days"). A bare number is minutes.</summary>
public static partial class PaprikaTimes
{
    [GeneratedRegex(@"^(\d{1,3}):(\d{1,2})$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Clock();

    [GeneratedRegex(
        @"(?<n>\d{1,6}(?:[.,]\d{1,3})?)\s*(?<u>days?|d|hours?|hrs?|h|minutes?|mins?|m)(?![a-z])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        1000
    )]
    private static partial Regex Part();

    [GeneratedRegex(@"^\d{1,6}$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Bare();

    /// <summary>The time the text says, or null when it is blank, zero or not a time.</summary>
    public static TimeSpan? Parse(string? text)
    {
        var plain = text?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(plain))
            return null;

        double minutes;
        if (Bare().IsMatch(plain))
            minutes = double.Parse(plain, CultureInfo.InvariantCulture);
        else if (Clock().Match(plain) is { Success: true } clock)
            minutes =
                (int.Parse(clock.Groups[1].Value, CultureInfo.InvariantCulture) * 60)
                + int.Parse(clock.Groups[2].Value, CultureInfo.InvariantCulture);
        else
        {
            var parts = Part().Matches(plain);
            var rest = Part().Replace(plain, "");
            if (parts.Count == 0 || rest.Replace("and", "").Any(char.IsLetterOrDigit))
                return null;

            minutes = parts.Sum(part =>
                double.Parse(part.Groups["n"].Value.Replace(',', '.'), CultureInfo.InvariantCulture)
                * part.Groups["u"].Value[0] switch
                {
                    'd' => 1440,
                    'h' => 60,
                    _ => 1,
                }
            );
        }

        return minutes > 0 && minutes < 100_000_000 ? TimeSpan.FromMinutes(minutes) : null;
    }
}
