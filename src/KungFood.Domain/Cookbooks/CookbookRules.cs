using KungFood.Domain.Text;

namespace KungFood.Domain.Cookbooks;

/// <summary>What a cookbook's name and description may be, how many recipes and sections it holds, and what counts as the same order.</summary>
public static class CookbookRules
{
    public const int NameMaxLength = 80;
    public const int DescriptionMaxLength = 500;
    public const int MaxRecipes = 500;
    public const int MaxSections = 50;
    public const int DifferentMinRecipes = 2;
    public const int DifferentMaxRecipes = 50;

    /// <summary>The name trimmed with inner whitespace collapsed; empty when nothing is left.</summary>
    public static string CleanName(string? typed) => TextKey.Clean(typed) ?? "";

    /// <summary>The first problem with a cleaned name, or null.</summary>
    public static CookbookNameProblem? FindNameProblem(string cleaned) =>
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

    /// <summary>
    /// Whether the sections can be added to <paramref name="current"/>: at least one, each holding a recipe, every recipe in the cookbook
    /// and in no section now, none twice, and each section id the cookbook's and used once. A section with no id is a new one.
    /// </summary>
    public static bool IsSuggestionFor(IReadOnlyList<SuggestedSection> sections, Cookbook current)
    {
        var recipes = sections.SelectMany(s => s.RecipeIds).ToList();
        var ids = sections
            .Where(s => s.SectionId is not null)
            .Select(s => s.SectionId!.Value)
            .ToList();
        return sections.Count > 0
            && sections.All(s => s.RecipeIds.Count > 0)
            && recipes.Distinct().Count() == recipes.Count
            && recipes.All(current.UnsectionedRecipeIds.Contains)
            && ids.Distinct().Count() == ids.Count
            && ids.All(id => current.Sections.Any(s => s.Id == id));
    }

    /// <summary>
    /// Whether the tags can be put on recipes of <paramref name="current"/>: at least one tag, each on a recipe, no recipe twice in a tag,
    /// and every recipe in the cookbook.
    /// </summary>
    public static bool IsTagSuggestionFor(IReadOnlyList<AcceptedTag> tags, Cookbook current)
    {
        var held = current.RecipeIds.ToHashSet();
        return tags.Count > 0
            && tags.All(t =>
                t.RecipeIds.Count > 0
                && t.RecipeIds.Distinct().Count() == t.RecipeIds.Count
                && t.RecipeIds.All(held.Contains)
            );
    }

    /// <summary>
    /// Whether the recipes can be marked as different from each other, or unmarked: 2 to 50 of them, none twice, all in
    /// <paramref name="current"/>.
    /// </summary>
    public static bool IsDifferentMarkFor(IReadOnlyList<Guid> recipeIds, Cookbook current) =>
        recipeIds.Count is >= DifferentMinRecipes and <= DifferentMaxRecipes
        && recipeIds.Distinct().Count() == recipeIds.Count
        && recipeIds.All(current.RecipeIds.ToHashSet().Contains);
}
