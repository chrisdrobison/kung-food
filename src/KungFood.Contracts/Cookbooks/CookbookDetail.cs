using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A cookbook with its recipes.</summary>
/// <param name="Id">The cookbook's id.</param>
/// <param name="Name">Its name.</param>
/// <param name="Recipes">Its recipes in the cookbook's own order, shaped as a recipe list shows them.</param>
/// <param name="Description">What it is for. Absent when it has none.</param>
public sealed record CookbookDetail(
    Guid Id,
    string Name,
    IReadOnlyList<RecipeListItem> Recipes,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Description = null
);
