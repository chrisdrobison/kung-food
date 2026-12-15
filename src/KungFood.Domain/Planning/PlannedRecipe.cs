namespace KungFood.Domain.Planning;

/// <summary>A recipe meal the week already holds, on its day.</summary>
public sealed record PlannedRecipe(DateOnly Day, Guid RecipeId);
