using KungFood.Domain.Recipes;

namespace KungFood.Domain.Menus;

/// <summary>A dish whose recipe exists, with the listing its times come from.</summary>
public sealed record TimedDish(Guid DishId, string Title, RecipeListing Recipe);
