namespace KungFood.Domain.Recipes;

public sealed record StepRemoved(Step Step, Guid GroupId, string? GroupName) : RecipeChange;
