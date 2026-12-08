namespace KungFood.Domain.Recipes;

public sealed record IngredientLineRemoved(IngredientLine Line, Guid GroupId, string? GroupName)
    : RecipeChange;
