namespace KungFood.Kitchen;

/// <summary>How much of a linked recipe an ingredient line asks for: the exact factor from the recipe's yield to the line's amount.</summary>
public static class SubRecipeScale
{
    private static readonly string[] BatchWords = ["batch", "batches", "recipe", "recipes"];

    /// <summary>
    /// The factor that makes the linked recipe produce what the line asks for, by weight, volume, batches or the thing its yield counts;
    /// null when none applies. Ranges count their low end.
    /// </summary>
    public static Rational? CalculateFactor(
        Quantity? line,
        string? lineFood,
        Rational? yieldAmount,
        string? yieldUnit
    )
    {
        if (line is null || line.Kind == QuantityKind.ToTaste || line.Lo.Sign <= 0)
        {
            return null;
        }
        var foodWords = SplitWords(lineFood);
        var yieldWords = SplitWords(yieldUnit);
        if (line.Unit is { } lineUnit)
        {
            return
                yieldAmount is { Sign: > 0 } amount
                && yieldUnit is not null
                && IngredientLineParser.FindUnit(yieldUnit) is { } unit
                && unit.Dimension == lineUnit.Dimension
                ? line.Lo * lineUnit.ToBase / (amount * unit.ToBase)
                : null;
        }
        if (
            foodWords.Length > 0
            && BatchWords.Contains(foodWords[0], StringComparer.OrdinalIgnoreCase)
        )
        {
            return line.Lo;
        }
        return
            yieldAmount is { Sign: > 0 } count
            && yieldWords.Length > 0
            && ContainsInARow(foodWords, yieldWords)
            ? line.Lo / count
            : null;
    }

    private static string[] SplitWords(string? text) =>
        text is null
            ? []
            :
            [
                .. text.Split(
                        ' ',
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                    )
                    .Select(word => word.Trim(',', '.', ';', ':', '(', ')'))
                    .Where(word => word.Length > 0),
            ];

    private static bool ContainsInARow(string[] food, string[] words)
    {
        for (var start = 0; start + words.Length <= food.Length; start++)
        {
            if (words.Select((word, i) => IsSameWord(food[start + i], word)).All(same => same))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsSameWord(string a, string b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase)
        || IsPluralOf(a, b)
        || IsPluralOf(b, a);

    private static bool IsPluralOf(string singular, string plural) =>
        plural.Length > singular.Length
        && (
            plural.Equals(singular + "s", StringComparison.OrdinalIgnoreCase)
            || plural.Equals(singular + "es", StringComparison.OrdinalIgnoreCase)
        );
}
