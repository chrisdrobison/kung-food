namespace KungFood.Domain.Recipes;

public sealed record StepMoved(
    Step Step,
    Guid FromGroupId,
    string? FromGroupName,
    Guid ToGroupId,
    string? ToGroupName
) : RecipeChange;
