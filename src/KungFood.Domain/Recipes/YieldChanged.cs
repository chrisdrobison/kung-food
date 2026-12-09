namespace KungFood.Domain.Recipes;

/// <summary>The yield was added (<paramref name="From"/> null), removed (<paramref name="To"/> null) or changed.</summary>
public sealed record YieldChanged(RecipeYield? From, RecipeYield? To) : RecipeChange;
