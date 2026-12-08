namespace KungFood.Domain.Recipes;

public sealed record StepGroupRenamed(Guid GroupId, string? From, string? To) : RecipeChange;
