namespace KungFood.Domain.Recipes;

public sealed record IngredientGroupAdded(Guid GroupId, string? Name) : RecipeChange;
