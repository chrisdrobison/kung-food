using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>One cookbook in a list.</summary>
/// <param name="Id">The cookbook's id.</param>
/// <param name="Name">Its name.</param>
/// <param name="RecipeCount">How many recipes it holds.</param>
/// <param name="Colour">Its colour.</param>
/// <param name="SharedWith">The names of the households that have accepted it, by name. Empty when none has.</param>
/// <param name="Description">What it is for. Absent when it has none.</param>
/// <param name="Cover">Its picture. Absent when it holds no recipe.</param>
public sealed record CookbookListItem(
    Guid Id,
    string Name,
    int RecipeCount,
    CookbookColour Colour,
    IReadOnlyList<string> SharedWith,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Description = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        CookbookCoverDetail? Cover = null
);
