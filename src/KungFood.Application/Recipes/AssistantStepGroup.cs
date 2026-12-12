namespace KungFood.Application.Recipes;

/// <param name="Name">The group's name, or null for an unnamed group.</param>
/// <param name="Steps">Each step as plain text.</param>
public sealed record AssistantStepGroup(string? Name, IReadOnlyList<string?> Steps);
