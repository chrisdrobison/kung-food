namespace KungFood.Contracts;

/// <summary>Asks for a recipe to be made to match one of its saved versions.</summary>
/// <param name="Version">The version of the recipe the caller last saw. A recipe changed since then is refused. Required.</param>
public sealed record RestoreRecipe(int? Version);
