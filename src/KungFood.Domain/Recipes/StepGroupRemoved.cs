namespace KungFood.Domain.Recipes;

public sealed record StepGroupRemoved(Guid GroupId, string? Name) : RecipeChange;
