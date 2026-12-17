namespace KungFood.Contracts;

/// <summary>What the pantry might hold after a recipe is cooked.</summary>
/// <param name="Rows">The foods of the recipe that are have or low, rows with a proposed change first, then the others, each in recipe order. Empty when nothing is on hand.</param>
public sealed record RecipePantryUseDetail(IReadOnlyList<PantryUseRowDetail> Rows);
