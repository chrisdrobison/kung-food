namespace KungFood.Domain.Recipes;

public sealed record IngredientNoteChanged(IngredientLine Before, IngredientLine After)
    : RecipeChange;
