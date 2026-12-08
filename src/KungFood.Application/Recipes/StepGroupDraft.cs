namespace KungFood.Application.Recipes;

public sealed record StepGroupDraft(string? Name, IReadOnlyList<string?> Steps);
