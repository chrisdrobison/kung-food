using KungFood.Kitchen;

namespace KungFood.Domain.Recipes;

/// <summary>
/// A recipe with its ingredient lines worked out at an exact <paramref name="Scale"/> and shown in <paramref name="Units"/>, by the Kitchen engine.
/// <paramref name="YieldText"/> is the scaled yield as shown; null when the recipe has none.
/// </summary>
public sealed record ScaledRecipe(
    Recipe Recipe,
    Rational Scale,
    RecipeUnits Units,
    string? YieldText,
    IReadOnlyList<ScaledIngredientGroup> IngredientGroups
)
{
    public bool HasEstimates => IngredientGroups.Any(g => g.Lines.Any(l => l.Estimate));
}
