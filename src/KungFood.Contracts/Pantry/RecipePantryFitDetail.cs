namespace KungFood.Contracts;

/// <summary>What the pantry says of one recipe, line by line.</summary>
/// <param name="Stocked">Whether the pantry has any food on hand. When it has none, the rest is empty.</param>
/// <param name="Missing">The names of the foods to buy, each once, in recipe order.</param>
/// <param name="Unrecognised">How many lines the food catalogue does not know; each is one more thing to buy.</param>
/// <param name="Lines">The recipe's ingredient lines with text, in recipe order.</param>
public sealed record RecipePantryFitDetail(
    bool Stocked,
    IReadOnlyList<string> Missing,
    int Unrecognised,
    IReadOnlyList<RecipeLineFitDetail> Lines
);
