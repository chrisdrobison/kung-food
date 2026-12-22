using System.Text.RegularExpressions;
using KungFood.Domain.Text;

namespace KungFood.Domain.Foods;

/// <summary>
/// What makes two food words the same word: lower case, accents removed, anything that is not a letter or digit a space,
/// a parenthetical dropped, and every word in its singular form.
/// </summary>
public static partial class FoodKey
{
    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Parenthetical();

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex Separators();

    public static string BuildFoodKey(string text) => string.Join(' ', SplitWords(text));

    public static string WithoutParentheses(string text) => Parenthetical().Replace(text, " ");

    public static IReadOnlyList<string> SplitWords(string text) =>
        [
            .. Separators()
                .Replace(
                    TextKey
                        .BuildTextKey(WithoutParentheses(text))
                        .Replace("'", "")
                        .Replace("’", ""),
                    " "
                )
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(ToSingular),
        ];

    public static string ToSingular(string word)
    {
        if (word.Length <= 3)
            return word;
        if (word.EndsWith("ies", StringComparison.Ordinal) && word.Length > 4)
            return word[..^3] + "y";
        if (word.EndsWith("oes", StringComparison.Ordinal))
            return word[..^2];
        switch (word)
        {
            case "leaves":
                return "leaf";
            case "loaves":
                return "loaf";
            case "halves":
                return "half";
        }
        if (
            word.EndsWith("sses", StringComparison.Ordinal)
            || word.EndsWith("shes", StringComparison.Ordinal)
            || word.EndsWith("ches", StringComparison.Ordinal)
            || word.EndsWith("xes", StringComparison.Ordinal)
        )
            return word[..^2];
        return
            word.EndsWith('s')
            && !word.EndsWith("ss", StringComparison.Ordinal)
            && !word.EndsWith("us", StringComparison.Ordinal)
            && !word.EndsWith("is", StringComparison.Ordinal)
            ? word[..^1]
            : word;
    }
}
