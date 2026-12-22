using KungFood.Domain.Recipes;
using KungFood.Domain.Text;
using KungFood.Kitchen;

namespace KungFood.Domain.Menus;

/// <summary>What a menu may hold and how it changes. Every change is a pure function that returns the whole menu.</summary>
public static class MenuRules
{
    public const int NameMaxLength = 80;
    public const int MaxMenus = 100;
    public const int MaxDishes = 30;

    /// <summary>The name trimmed; null when it is blank or over <see cref="NameMaxLength"/> characters.</summary>
    public static string? CleanName(string? typed) =>
        TextKey.Clean(typed) is { Length: <= NameMaxLength } name ? name : null;

    public static Menu Create(Guid id, string name, DateOnly date, TimeOnly serveTime) =>
        new(id, name, date, ToMinute(serveTime), []);

    public static Menu Change(Menu menu, string name, DateOnly date, TimeOnly serveTime) =>
        menu with
        {
            Name = name,
            Date = date,
            ServeTime = ToMinute(serveTime),
        };

    /// <summary>Why the recipe cannot be added to the menu, or null.</summary>
    public static MenuDishProblem? FindAddDishProblem(Menu menu, Guid recipeId) =>
        menu.Dishes.Any(d => d.RecipeId == recipeId) ? MenuDishProblem.RecipeOnMenu
        : menu.Dishes.Count >= MaxDishes ? MenuDishProblem.Full
        : null;

    /// <summary>Puts the dish last.</summary>
    public static Menu AddDish(Menu menu, MenuDish dish) =>
        menu with
        {
            Dishes = [.. menu.Dishes, dish],
        };

    /// <summary>Replaces a dish's scale; null when the menu has no such dish.</summary>
    public static Menu? SetScale(Menu menu, Guid dishId, Rational scale) =>
        menu.Dishes.All(d => d.Id != dishId)
            ? null
            : menu with
            {
                Dishes =
                [
                    .. menu.Dishes.Select(d => d.Id == dishId ? d with { Scale = scale } : d),
                ],
            };

    /// <summary>Takes a dish off; null when the menu has no such dish.</summary>
    public static Menu? RemoveDish(Menu menu, Guid dishId) =>
        menu.Dishes.All(d => d.Id != dishId)
            ? null
            : menu with
            {
                Dishes = [.. menu.Dishes.Where(d => d.Id != dishId)],
            };

    /// <summary>
    /// The menu as it is read. <paramref name="recipes"/> are the household's recipes by id, with their photos: a dish whose recipe is not among
    /// them is gone, and has no times.
    /// </summary>
    public static MenuView BuildView(Menu menu, IReadOnlyDictionary<Guid, RecipeListing> recipes)
    {
        var dishes = menu
            .Dishes.Select(d =>
                recipes.TryGetValue(d.RecipeId, out var recipe)
                    ? new MenuDishView(d, recipe.Title, false, recipe.Photo)
                    : new MenuDishView(d, d.Title, true, null)
            )
            .ToList();
        var timed = dishes
            .Where(d => !d.RecipeGone)
            .Select(d => new TimedDish(d.Dish.Id, d.Title, recipes[d.Dish.RecipeId]));
        return new MenuView(
            menu,
            dishes,
            MenuTimeline.BuildTimeline(menu.Date, menu.ServeTime, timed)
        );
    }

    public static MenuSummary Summarise(Menu menu) =>
        new(menu.Id, menu.Name, menu.Date, menu.ServeTime, menu.Dishes.Count);

    private static TimeOnly ToMinute(TimeOnly time) => new(time.Hour, time.Minute);
}
