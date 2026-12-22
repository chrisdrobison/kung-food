using KungFood.Web.PublicPages;

namespace KungFood.Web.PrintPages;

/// <summary>A recipe's page. <paramref name="Part"/> is the section's name, set only on the first recipe of a section.</summary>
public sealed record PrintRecipeView(
    int Number,
    string? Part,
    string Title,
    IReadOnlyList<FactView> Facts,
    PrintPhoto? Photo,
    IReadOnlyList<RecipeGroupView> Ingredients,
    IReadOnlyList<RecipeGroupView> Steps,
    IReadOnlyList<string> Notes,
    string? SourceHost
);
