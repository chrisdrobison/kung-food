namespace KungFood.Domain.Recipes;

public sealed record IngredientGroupRenamed(Guid GroupId, string? From, string? To) : RecipeChange;
