namespace KungFood.Domain.Recipes;

/// <summary>A named section of steps, or the one unnamed group of a recipe with no sections.</summary>
public sealed record StepGroup(Guid Id, string? Name, IReadOnlyList<Step> Steps);
