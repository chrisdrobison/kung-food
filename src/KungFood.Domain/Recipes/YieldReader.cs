using System.Text.RegularExpressions;
using KungFood.Kitchen;

namespace KungFood.Domain.Recipes;

/// <summary>
/// Reads the words a page gives for a yield ("Serves 6", "Makes 24 cookies", "4 to 6 servings") into a <see cref="RecipeYield"/>.
/// Plain code, never a model. It reads an amount only when digits come first and what follows is plainly the thing counted;
/// otherwise the whole text is kept as words with no amount.
/// </summary>
public static partial class YieldReader
{
    private const string Fractions = "¼½¾⅓⅔⅛⅜⅝⅞";
    private const string Number =
        $@"(?:\d+\s+\d+/\d+|\d+/\d+|\d+\s*[{Fractions}]|[{Fractions}]|\d+(?:\.\d+)?)";

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(
        @"^(?<label>yields?|serves|servings?|makes?)(?:\s*:\s*|\s+|$)",
        RegexOptions.IgnoreCase
    )]
    private static partial Regex Label();

    [GeneratedRegex($@"^(?<lo>{Number})(?:\s*[-–—]\s*(?<hi>{Number})|\s+to\s+(?<hi>{Number}))?")]
    private static partial Regex Amounts();

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Parenthetical();

    private static readonly HashSet<string> SizeWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "inch",
        "inches",
        "in",
        "in.",
        "cm",
        "mm",
        "centimeter",
        "centimeters",
        "centimetre",
        "centimetres",
        "millimeter",
        "millimeters",
        "x",
        "by",
    };

    public static RecipeYield? Read(string? text)
    {
        var whole = Whitespace().Replace(text ?? "", " ").Trim();
        var label = Label().Match(whole);
        var rest = label.Success ? whole[label.Length..].Trim() : whole;
        if (rest.Length == 0)
            return null;

        var named =
            label.Success
            && label.Groups["label"].Value.StartsWith("yield", StringComparison.OrdinalIgnoreCase)
                ? rest
                : whole;
        return Amount(rest, label) ?? Words(named);
    }

    private static RecipeYield? Amount(string rest, Match label)
    {
        var read = Amounts().Match(rest);
        if (!read.Success)
            return null;

        var lo = IngredientLineParser.ParseAmount(read.Groups["lo"].Value);
        if (lo is not { } low || low.Sign <= 0 || low > RecipeRules.YieldAmountMax)
            return null;
        Rational? high = null;
        if (read.Groups["hi"].Success)
        {
            high = IngredientLineParser.ParseAmount(read.Groups["hi"].Value);
            if (high is not { } top || top <= low || top > RecipeRules.YieldAmountMax)
                return null;
        }

        var after = rest[read.Length..];
        if (after.Length > 0 && (after[0] is '-' or '–' or '—' or '(' || char.IsDigit(after[0])))
            return null;
        var unit = after.Trim().TrimStart('.', ',', ';', ':').Trim().TrimEnd('.', ',', ';').Trim();
        if (unit.Length == 0)
        {
            var counts =
                label.Success
                && !label
                    .Groups["label"]
                    .Value.StartsWith("make", StringComparison.OrdinalIgnoreCase)
                && !label
                    .Groups["label"]
                    .Value.StartsWith("yield", StringComparison.OrdinalIgnoreCase);
            return new RecipeYield(low, high, counts ? "servings" : null);
        }

        var firstWord = unit.Split(' ', 2)[0];
        if (
            SizeWords.Contains(firstWord)
            || unit[0] == '('
            || Parenthetical().Replace(unit, "").Any(char.IsDigit)
            || unit.Length > RecipeRules.YieldUnitMaxLength
        )
            return null;
        return new RecipeYield(low, high, unit);
    }

    private static RecipeYield? Words(string words) =>
        words.Length is > 0 and <= RecipeRules.YieldUnitMaxLength
            ? new RecipeYield(null, null, words)
            : null;
}
