namespace KungFood.Contracts;

/// <summary>A recipe to put last on a menu.</summary>
/// <param name="RecipeId">The recipe's id. It must be the household's and not already on the menu.</param>
/// <param name="Scale">The factor the recipe is cooked at, exact. Omitted means 1. Above 0, each part at most 1,000,000.</param>
public sealed record NewMenuDish(Guid RecipeId, Fraction? Scale = null);
