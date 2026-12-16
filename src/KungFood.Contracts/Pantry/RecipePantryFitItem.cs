namespace KungFood.Contracts;

/// <summary>What one recipe needs from the store.</summary>
/// <param name="RecipeId">The recipe's id.</param>
/// <param name="Missing">The names of the foods to buy, each once, in recipe order.</param>
/// <param name="Unrecognised">How many lines the food catalogue does not know; each is one more thing to buy.</param>
public sealed record RecipePantryFitItem(
    Guid RecipeId,
    IReadOnlyList<string> Missing,
    int Unrecognised
);
