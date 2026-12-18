namespace KungFood.Domain.Recipes;

public sealed record IngredientSubRecipeChanged(IngredientLine Before, IngredientLine After)
    : RecipeChange;
