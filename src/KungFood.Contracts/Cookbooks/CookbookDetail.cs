using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A cookbook with its recipes.</summary>
/// <param name="Id">The cookbook's id.</param>
/// <param name="Name">Its name.</param>
/// <param name="Recipes">All its recipes in the cookbook's own order (those in no section, then each section's), shaped as a recipe list shows them.</param>
/// <param name="Sections">Its sections in order, empty ones too. A recipe that is in none of them is in no section.</param>
/// <param name="Description">What it is for. Absent when it has none.</param>
public sealed record CookbookDetail(
    Guid Id,
    string Name,
    IReadOnlyList<RecipeListItem> Recipes,
    IReadOnlyList<CookbookSectionItem> Sections,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Description = null
);
