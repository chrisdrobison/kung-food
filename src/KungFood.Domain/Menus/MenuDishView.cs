using KungFood.Domain.RecipePhotos;

namespace KungFood.Domain.Menus;

/// <summary>
/// A dish as it is read. <paramref name="Title"/> is the recipe's current title, or the one kept when added once <paramref name="RecipeGone"/>.
/// <paramref name="Photo"/> is the recipe's, null when it has none or the recipe is gone.
/// </summary>
public sealed record MenuDishView(MenuDish Dish, string Title, bool RecipeGone, RecipePhoto? Photo);
