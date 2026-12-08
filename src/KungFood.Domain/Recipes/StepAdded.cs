namespace KungFood.Domain.Recipes;

public sealed record StepAdded(Step Step, Guid GroupId, string? GroupName) : RecipeChange;
