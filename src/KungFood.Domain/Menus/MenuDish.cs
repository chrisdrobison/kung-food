using KungFood.Kitchen;

namespace KungFood.Domain.Menus;

/// <summary>
/// A recipe on a menu at a scale. <paramref name="Title"/> is the recipe's title as it was when added; there is no foreign key to the recipe,
/// so the dish outlives it. Dishes are in the order they were added.
/// </summary>
public sealed record MenuDish(Guid Id, Guid RecipeId, string Title, Rational Scale);
