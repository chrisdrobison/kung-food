namespace KungFood.Domain.Recipes;

public sealed record StepGroupAdded(Guid GroupId, string? Name) : RecipeChange;
