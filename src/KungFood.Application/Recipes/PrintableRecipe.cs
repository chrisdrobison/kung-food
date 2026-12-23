using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Application.Recipes;

/// <summary>What a recipe's print page shows: the recipe, with its photo when it has one, the scale factor and each ingredient line at it.</summary>
public sealed record PrintableRecipe(
    Recipe Recipe,
    Rational Factor,
    IReadOnlyList<ShownIngredientGroup> IngredientGroups
);
