using KungFood.Web.PublicPages;

namespace KungFood.Web.PrintPages;

/// <summary>
/// A recipe on a print page. <paramref name="Number"/> is its number in a cookbook and null when it is printed alone;
/// <paramref name="Part"/> is the section's name, set only on the first recipe of a section.
/// </summary>
public sealed record PrintRecipeView(
    int? Number,
    string? Part,
    string Title,
    IReadOnlyList<FactView> Facts,
    PrintPhoto? Photo,
    IReadOnlyList<PrintIngredientGroup> Ingredients,
    IReadOnlyList<RecipeGroupView> Steps,
    IReadOnlyList<string> Notes,
    string? SourceHost,
    string? ScaledLine = null,
    string? WeightNote = null
);
