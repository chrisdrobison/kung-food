using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A dish of a listed menu.</summary>
/// <param name="RecipeId">The recipe's id.</param>
/// <param name="Title">The recipe's current title, or the one kept when the dish was added once <paramref name="RecipeGone"/>.</param>
/// <param name="RecipeGone">True when the recipe was deleted.</param>
/// <param name="Photo">The recipe's photo. Absent when it has none and when the recipe is gone.</param>
public sealed record MenuListDish(
    Guid RecipeId,
    string Title,
    bool RecipeGone,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        RecipePhotoDetail? Photo = null
);
