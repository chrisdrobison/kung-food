namespace KungFood.Domain.Recipes;

public sealed record IngredientLineAdded(IngredientLine Line, Guid GroupId, string? GroupName)
    : RecipeChange;
