namespace KungFood.Application.Recipes;

/// <param name="Name">The group's name, or null for an unnamed group.</param>
/// <param name="Lines">Each ingredient as a cook would write it, such as "2 cups flour, sifted". The server reads the amount, unit and food.</param>
public sealed record AssistantIngredientGroup(string? Name, IReadOnlyList<string?> Lines);
