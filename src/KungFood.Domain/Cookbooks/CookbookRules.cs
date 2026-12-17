using KungFood.Domain.Text;

namespace KungFood.Domain.Cookbooks;

/// <summary>What a cookbook's name and description may be, how many recipes and sections it holds, and what counts as the same order.</summary>
public static class CookbookRules
{
    public const int NameMaxLength = 80;
    public const int DescriptionMaxLength = 500;
    public const int MaxRecipes = 500;
    public const int MaxSections = 50;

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

    /// <summary>
    /// Whether the proposed order holds each recipe and each section of <paramref name="current"/> exactly once and nothing else.
    /// A recipe may be in another section than before.
    /// </summary>
    public static bool IsOrderOf(
        IReadOnlyList<Guid> unsectioned,
        IReadOnlyList<CookbookSectionOrder> sections,
        Cookbook current
    )
    {
        var recipes = unsectioned.Concat(sections.SelectMany(s => s.RecipeIds)).ToList();
        var sectionIds = sections.Select(s => s.Id).ToList();
        return recipes.Count == current.RecipeIds.Count
            && recipes.Distinct().Count() == recipes.Count
            && recipes.ToHashSet().SetEquals(current.RecipeIds)
            && sectionIds.Count == current.Sections.Count
            && sectionIds.Distinct().Count() == sectionIds.Count
            && sectionIds.ToHashSet().SetEquals(current.Sections.Select(s => s.Id));
    }
}
