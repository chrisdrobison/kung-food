namespace KungFood.Domain.Recipes;

public sealed record IngredientFoodChanged(IngredientLine Before, IngredientLine After)
    : RecipeChange;
