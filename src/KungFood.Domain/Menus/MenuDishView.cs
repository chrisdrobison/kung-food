using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Menus;

/// <summary>
/// A dish as it is read. <paramref name="Title"/> is the recipe's current title, or the one kept when added once <paramref name="RecipeGone"/>.
/// <paramref name="Yield"/> is what the recipe makes, null when it says nothing or the recipe is gone. <paramref name="Photo"/> is the recipe's, null when it has none or the recipe is gone.
/// </summary>
public sealed record MenuDishView(
    MenuDish Dish,
    string Title,
    bool RecipeGone,
    RecipePhoto? Photo,
    RecipeYield? Yield = null
);
