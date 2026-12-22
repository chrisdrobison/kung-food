using KungFood.Kitchen;

namespace KungFood.Domain.Imports;

/// <summary>
/// Whether a line the parser did read still looks read wrongly. Pure and deterministic: it only asks a person (or the model job) to look,
/// so a food whose name has a digit in it, such as "7-spice mix", is flagged too.
/// </summary>
public static class LineDoubt
{
    public static bool IsDoubtful(string text, Quantity? quantity, string? food)
    {
        if (food is null)
            return false;
        return food.Any(IsNumeral)
            || StartsWithMultiplier(food)
            || (quantity is null && text.Any(IsNumeral));
    }

    private static bool IsNumeral(char c) => char.IsDigit(c) || IsFractionGlyph(c);

    private static bool IsFractionGlyph(char c) =>
        c is (>= '¼' and <= '¾') or (>= '⅐' and <= '⅟') or '↉';

    private static bool StartsWithMultiplier(string food) =>
        food is [('x' or 'X' or '×'), var next, ..] && (next == ' ' || char.IsDigit(next));
}
