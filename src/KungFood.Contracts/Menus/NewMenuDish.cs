namespace KungFood.Contracts;

/// <summary>A recipe to put on a menu.</summary>
/// <param name="RecipeId">The recipe's id. It must be the household's and not already on the menu.</param>
/// <param name="Scale">The factor the recipe is cooked at, exact. Omitted means the scale that serves the menu's people, or 1 when that cannot be said. Above 0, each part at most 1,000,000.</param>
/// <param name="Position">Where among the dishes, from 0. Omitted or past the end is last; below 0 is first.</param>
public sealed record NewMenuDish(Guid RecipeId, Fraction? Scale = null, int? Position = null);
