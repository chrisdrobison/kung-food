namespace KungFood.Domain.Recipes;

public sealed record IngredientTextChanged(IngredientLine Before, IngredientLine After)
    : RecipeChange;
