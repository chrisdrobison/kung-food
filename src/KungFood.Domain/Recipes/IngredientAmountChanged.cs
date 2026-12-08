namespace KungFood.Domain.Recipes;

/// <summary>The line's quantity or its unit differs; <paramref name="Before"/> and <paramref name="After"/> carry both.</summary>
public sealed record IngredientAmountChanged(IngredientLine Before, IngredientLine After)
    : RecipeChange;
