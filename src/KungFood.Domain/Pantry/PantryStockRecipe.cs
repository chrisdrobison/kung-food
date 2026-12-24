using KungFood.Domain.Recipes;

namespace KungFood.Domain.Pantry;

/// <summary>A recipe that uses a pantry item, as a list shows it, and what it needs from the store.</summary>
public sealed record PantryStockRecipe(RecipeListing Listing, RecipeShortfall Shortfall);
