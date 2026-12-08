namespace KungFood.Contracts;

/// <param name="Name">A section name such as Marinade, up to 100 characters. Omitted for an unnamed group.</param>
/// <param name="Lines">The ingredient lines in order. Omitted means none.</param>
public sealed record NewIngredientGroup(string? Name, IReadOnlyList<NewIngredientLine>? Lines);
