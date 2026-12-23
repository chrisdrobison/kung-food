using System.Globalization;
using KungFood.Contracts;

namespace KungFood.SampleData.Model;

public static class QuantityParser
{
    /// <summary>Reads "2", "1/2" or "1 1/2" as an exact fraction.</summary>
    public static Fraction? ParseQuantity(string? text, string owner)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var fraction = parts[^1].Split('/');
        var whole = 0L;
        var top = 0L;
        var bottom = 1L;
        var read =
            parts.Length <= 2
            && (parts.Length == 1 || (fraction.Length == 2 && TryRead(parts[0], out whole)))
            && fraction.Length <= 2
            && TryRead(fraction[0], out top)
            && (fraction.Length == 1 || TryRead(fraction[1], out bottom))
            && bottom > 0;

        return read
            ? new Fraction(whole * bottom + top, bottom)
            : throw new SampleDataException($"{owner}: \"{text}\" is not a quantity.");
    }

    private static bool TryRead(string text, out long number) =>
        long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number);
}
