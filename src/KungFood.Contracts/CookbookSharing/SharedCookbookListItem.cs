using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>One cookbook of another household that the household reads.</summary>
/// <param name="Id">The cookbook's id.</param>
/// <param name="Name">Its name.</param>
/// <param name="RecipeCount">How many recipes it holds.</param>
/// <param name="HouseholdName">The name of the household that has it.</param>
/// <param name="Description">What it is for. Absent when it has none.</param>
public sealed record SharedCookbookListItem(
    Guid Id,
    string Name,
    int RecipeCount,
    string HouseholdName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Description = null
);
