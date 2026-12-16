namespace KungFood.Contracts;

/// <summary>What one recipe needs from the store.</summary>
/// <param name="RecipeId">The recipe's id.</param>
/// <param name="Missing">The names of the foods to buy, each once, in recipe order.</param>
/// <param name="Substituted">The names of the foods to buy that something on hand can stand in for, each once, in recipe order.</param>
/// <param name="Unrecognised">How many lines the food catalogue does not know; each is one more thing to buy.</param>
/// <param name="UseSoon">The foods of the recipe's own lines that are due soon, each once, soonest first, then by name.</param>
public sealed record RecipePantryFitItem(
    Guid RecipeId,
    IReadOnlyList<string> Missing,
    IReadOnlyList<string> Substituted,
    int Unrecognised,
    IReadOnlyList<FoodDueSoonDetail> UseSoon
);
