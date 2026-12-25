using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A recipe on a menu.</summary>
/// <param name="Id">The dish's id.</param>
/// <param name="RecipeId">The recipe's id.</param>
/// <param name="Title">The recipe's current title, or the one kept when the dish was added once <paramref name="RecipeGone"/>.</param>
/// <param name="Scale">The factor the recipe is cooked at, exact.</param>
/// <param name="RecipeGone">True when the recipe was deleted. The dish stays, has no times and can be removed.</param>
/// <param name="Photo">The recipe's photo. Absent when it has none and when the recipe is gone.</param>
/// <param name="Yield">What the recipe makes. Absent when it says nothing and when the recipe is gone.</param>
public sealed record MenuDishDetail(
    Guid Id,
    Guid RecipeId,
    string Title,
    Fraction Scale,
    bool RecipeGone,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        RecipePhotoDetail? Photo = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        YieldDetail? Yield = null
);
