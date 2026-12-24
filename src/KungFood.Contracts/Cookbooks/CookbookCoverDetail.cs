using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A cookbook's picture, taken from one of its recipes.</summary>
/// <param name="RecipeId">The recipe it comes from.</param>
/// <param name="Title">That recipe's name.</param>
/// <param name="Chosen">Whether a member chose the recipe.</param>
/// <param name="Photo">The recipe's photo. Absent when it has none.</param>
public sealed record CookbookCoverDetail(
    Guid RecipeId,
    string Title,
    bool Chosen,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        RecipePhotoDetail? Photo = null
);
