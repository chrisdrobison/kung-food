using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A cookbook of another household with its recipes as they are now.</summary>
/// <param name="Id">The cookbook's id.</param>
/// <param name="Name">Its name.</param>
/// <param name="HouseholdName">The name of the household that has it.</param>
/// <param name="Recipes">Its recipes in the cookbook's own order. They carry no tags and no last cooked date.</param>
/// <param name="Description">What it is for. Absent when it has none.</param>
public sealed record SharedCookbookDetail(
    Guid Id,
    string Name,
    string HouseholdName,
    IReadOnlyList<RecipeListItem> Recipes,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Description = null
);
