namespace KungFood.Application.Recipes;

/// <param name="Id">On an update, the id of an existing step group of the recipe to keep; null for a new group.</param>
public sealed record StepGroupInput(string? Name, IReadOnlyList<StepInput> Steps, Guid? Id = null);
