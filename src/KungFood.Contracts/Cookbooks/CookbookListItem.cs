using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>One cookbook in a list.</summary>
/// <param name="Id">The cookbook's id.</param>
/// <param name="Name">Its name.</param>
/// <param name="RecipeCount">How many recipes it holds.</param>
/// <param name="Description">What it is for. Absent when it has none.</param>
public sealed record CookbookListItem(
    Guid Id,
    string Name,
    int RecipeCount,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Description = null
);
