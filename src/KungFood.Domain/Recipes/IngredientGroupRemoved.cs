namespace KungFood.Domain.Recipes;

public sealed record IngredientGroupRemoved(Guid GroupId, string? Name) : RecipeChange;
