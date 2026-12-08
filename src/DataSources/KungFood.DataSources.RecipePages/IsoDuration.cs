using System.Globalization;
using System.Text.RegularExpressions;

namespace KungFood.DataSources.RecipePages;

internal static partial class IsoDuration
{
    private const string Number = @"(\d{1,6}(?:[.,]\d{1,6})?)";

    [GeneratedRegex(
        $"^P(?:{Number}W)?(?:{Number}D)?(?:T(?:{Number}H)?(?:{Number}M)?(?:{Number}S)?)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        1000
    )]
    private static partial Regex Pattern();

    /// <summary>The length of an ISO 8601 duration such as PT1H30M; null when it is unreadable or zero.</summary>
    public static TimeSpan? Parse(string? text)
    {
        var match = Pattern().Match(text?.Trim() ?? "");
        if (!match.Success)
            return null;

        double seconds = 0;
        var any = false;
        double[] unit = [7 * 86400, 86400, 3600, 60, 1];
        for (var i = 0; i < unit.Length; i++)
        {
            var group = match.Groups[i + 1];
            if (!group.Success)
                continue;
            any = true;
            seconds +=
                double.Parse(group.Value.Replace(',', '.'), CultureInfo.InvariantCulture) * unit[i];
        }

        return any && seconds > 0 ? TimeSpan.FromSeconds(seconds) : null;
    }
}
