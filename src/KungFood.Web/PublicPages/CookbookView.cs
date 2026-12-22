namespace KungFood.Web.PublicPages;

/// <summary>
/// The cookbook page: its name, description, how many recipes it has, the recipes in no section, then each section that holds a recipe.
/// <paramref name="Cards"/> are those in no section.
/// </summary>
public sealed record CookbookView(
    string Name,
    string? Description,
    string Count,
    IReadOnlyList<RecipeCardView> Cards,
    IReadOnlyList<CookbookSectionView> Sections
);
