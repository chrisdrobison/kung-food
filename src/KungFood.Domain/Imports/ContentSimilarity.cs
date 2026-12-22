using System.Globalization;
using System.Text;

namespace KungFood.Domain.Imports;

/// <summary>Decides, from titles and the foods of ingredient lines alone, whether two recipes are the same dish. No quantity is looked at.</summary>
public static class ContentSimilarity
{
    /// <summary>The least share of title words two titles must have in common.</summary>
    public const double TitleThreshold = 0.8;

    /// <summary>The least share of foods two recipes must have in common.</summary>
    public const double FoodThreshold = 0.7;

    /// <summary>The fewest foods each recipe needs for its ingredients to say anything.</summary>
    public const int MinimumFoods = 3;

    private static readonly HashSet<string> NoiseWords =
    [
        "recipe",
        "recipes",
        "the",
        "best",
        "easy",
        "a",
        "an",
    ];

    public static IReadOnlySet<string> ExtractTitleWords(string? title) =>
        SplitWords(title).Where(word => !NoiseWords.Contains(word)).ToHashSet();

    public static IReadOnlySet<string> BuildFoodSet(IEnumerable<string?> foods) =>
        foods
            .Select(food => string.Join(' ', SplitWords(food).Select(ToSingular)))
            .Where(food => food.Length > 0)
            .ToHashSet();

    /// <summary>The title and food similarity of two recipes when they count as the same dish; null when they do not.</summary>
    public static (double Titles, double Foods)? Compare(
        IReadOnlySet<string> titleA,
        IReadOnlySet<string> foodsA,
        IReadOnlySet<string> titleB,
        IReadOnlySet<string> foodsB,
        double titleThreshold = TitleThreshold
    )
    {
        if (titleA.Count == 0 || titleB.Count == 0)
            return null;
        if (foodsA.Count < MinimumFoods || foodsB.Count < MinimumFoods)
            return null;
        var titles = ComputeJaccardIndex(titleA, titleB);
        if (titles < titleThreshold)
            return null;
        var foods = ComputeJaccardIndex(foodsA, foodsB);
        return foods >= FoodThreshold ? (titles, foods) : null;
    }

    public static bool AreSimilar(
        string? titleA,
        IEnumerable<string?> foodsA,
        string? titleB,
        IEnumerable<string?> foodsB
    ) =>
        Compare(
            ExtractTitleWords(titleA),
            BuildFoodSet(foodsA),
            ExtractTitleWords(titleB),
            BuildFoodSet(foodsB)
        )
            is not null;

    private static double ComputeJaccardIndex(IReadOnlySet<string> a, IReadOnlySet<string> b)
    {
        var shared = a.Count(b.Contains);
        return (double)shared / (a.Count + b.Count - shared);
    }

    private static string[] SplitWords(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];
        var folded = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            if (c is '\'' or '’')
                continue;
            folded.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        }
        return folded.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    private static string ToSingular(string word) =>
        word switch
        {
            { Length: > 4 } when word.EndsWith("ies", StringComparison.Ordinal) => word[..^3] + "y",
            { Length: > 4 }
                when word.EndsWith("oes", StringComparison.Ordinal)
                    || word.EndsWith("ches", StringComparison.Ordinal)
                    || word.EndsWith("shes", StringComparison.Ordinal)
                    || word.EndsWith("xes", StringComparison.Ordinal)
                    || word.EndsWith("sses", StringComparison.Ordinal) => word[..^2],
            { Length: > 3 }
                when word.EndsWith('s')
                    && !word.EndsWith("ss", StringComparison.Ordinal)
                    && !word.EndsWith("us", StringComparison.Ordinal) => word[..^1],
            _ => word,
        };
}
