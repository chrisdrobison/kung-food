using KungFood.Domain.Text;

namespace KungFood.Domain.Cookbooks;

/// <summary>What a cookbook's name and description may be, how many recipes it holds, and what counts as the same order.</summary>
public static class CookbookRules
{
    public const int NameMaxLength = 80;
    public const int DescriptionMaxLength = 500;
    public const int MaxRecipes = 500;

    /// <summary>The name trimmed with inner whitespace collapsed; empty when nothing is left.</summary>
    public static string CleanName(string? typed) => TextKey.Clean(typed) ?? "";

    /// <summary>The first problem with a cleaned name, or null.</summary>
    public static CookbookNameProblem? NameProblem(string cleaned) =>
        cleaned.Length switch
        {
            0 => CookbookNameProblem.Blank,
            > NameMaxLength => CookbookNameProblem.TooLong,
            _ => null,
        };

    /// <summary>The description trimmed; null when nothing is left.</summary>
    public static string? CleanDescription(string? typed) =>
        string.IsNullOrWhiteSpace(typed) ? null : typed.Trim();

    /// <summary>Whether <paramref name="proposed"/> holds each of <paramref name="current"/> exactly once and nothing else.</summary>
    public static bool IsReorderingOf(IReadOnlyList<Guid> proposed, IReadOnlyList<Guid> current) =>
        proposed.Count == current.Count
        && proposed.Distinct().Count() == proposed.Count
        && proposed.ToHashSet().SetEquals(current);
}
