namespace KungFood.Domain.Recipes;

public sealed record IngredientLineMoved(
    IngredientLine Line,
    Guid FromGroupId,
    string? FromGroupName,
    Guid ToGroupId,
    string? ToGroupName
) : RecipeChange;
