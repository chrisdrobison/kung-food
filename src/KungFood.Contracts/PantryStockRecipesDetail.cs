namespace KungFood.Contracts;

/// <summary>The recipes that use one pantry item, fewest to buy first.</summary>
/// <param name="Recipes">The recipes, at most 20.</param>
public sealed record PantryStockRecipesDetail(IReadOnlyList<PantryStockRecipeItem> Recipes);
