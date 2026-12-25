using KungFood.Domain.CookLog;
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
    public const int MaxPeople = 100;

    private static readonly HashSet<string> ServingUnits = new(StringComparer.OrdinalIgnoreCase)
    {
        "",
        "serving",
        "servings",
        "portion",
        "portions",
        "person",
        "persons",
        "people",
    };

    /// <summary>The name trimmed; null when it is blank or over <see cref="NameMaxLength"/> characters.</summary>
    public static string? CleanName(string? typed) =>
        TextKey.Clean(typed) is { Length: <= NameMaxLength } name ? name : null;

    /// <summary>Whether a menu may be for this many people: unsaid, or from 1 to <see cref="MaxPeople"/>.</summary>
    public static bool IsValidPeople(int? people) => people is null or (>= 1 and <= MaxPeople);

    /// <summary>
    /// The scale a dish starts at when none is sent: the one that serves <paramref name="people"/>, counting from the low end of a range.
    /// 1 when the menu says no people, the yield counts no servings, or the scale would be out of a scale's bounds.
    /// </summary>
    public static Rational ComputeStartingScale(int? people, RecipeYield? yield) =>
        people is { } count && FindServings(yield) is { } servings
            ? FindScaleWithinBounds(count / servings) ?? Rational.One
            : Rational.One;

    public static Menu Create(
        Guid id,
        string name,
        DateOnly date,
        TimeOnly serveTime,
        int? people = null
    ) => new(id, name, date, ToMinute(serveTime), [], people);

    /// <summary>
    /// Replaces a menu's name, day, serving time and people. When the people change from one number to another, a dish that served exactly
    /// the old number is rescaled to serve the new one. <paramref name="yields"/> are the dishes' recipes' yields by recipe id.
    /// </summary>
    public static Menu Change(
        Menu menu,
        string name,
        DateOnly date,
        TimeOnly serveTime,
        int? people,
        IReadOnlyDictionary<Guid, RecipeYield> yields
    ) =>
        menu with
        {
            Name = name,
            Date = date,
            ServeTime = ToMinute(serveTime),
            People = people,
            Dishes =
                menu.People is { } old && people is { } now && old != now
                    ? [.. menu.Dishes.Select(d => RescaleDish(d, old, now, yields))]
                    : menu.Dishes,
        };

    /// <summary>Why the recipe cannot be added to the menu, or null.</summary>
    public static MenuDishProblem? FindAddDishProblem(Menu menu, Guid recipeId) =>
        menu.Dishes.Any(d => d.RecipeId == recipeId) ? MenuDishProblem.RecipeOnMenu
        : menu.Dishes.Count >= MaxDishes ? MenuDishProblem.Full
        : null;

    /// <summary>Puts the dish at a position from 0, last when the position is past the end or unsaid.</summary>
    public static Menu AddDish(Menu menu, MenuDish dish, int? position = null)
    {
        var at = Math.Clamp(position ?? menu.Dishes.Count, 0, menu.Dishes.Count);
        return menu with { Dishes = [.. menu.Dishes.Take(at), dish, .. menu.Dishes.Skip(at)] };
    }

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
                    ? new MenuDishView(d, recipe.Title, false, recipe.Photo, recipe.Yield)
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

    /// <summary>The servings a yield counts, at the low end of a range; null when it has no amount above 0 or counts something else.</summary>
    private static Rational? FindServings(RecipeYield? yield) =>
        yield is { Amount: { Sign: > 0 } amount } && ServingUnits.Contains(yield.Unit?.Trim() ?? "")
            ? amount
            : null;

    private static Rational? FindScaleWithinBounds(Rational scale) =>
        scale.Numerator <= CookLogRules.ScalePartMax
        && scale.Denominator <= CookLogRules.ScalePartMax
            ? scale
            : null;

    private static MenuDish RescaleDish(
        MenuDish dish,
        int old,
        int now,
        IReadOnlyDictionary<Guid, RecipeYield> yields
    ) =>
        FindServings(yields.GetValueOrDefault(dish.RecipeId)) is { } servings
        && servings * dish.Scale == old
        && FindScaleWithinBounds(now / servings) is { } scale
            ? dish with
            {
                Scale = scale,
            }
            : dish;

    private static TimeOnly ToMinute(TimeOnly time) => new(time.Hour, time.Minute);
}
