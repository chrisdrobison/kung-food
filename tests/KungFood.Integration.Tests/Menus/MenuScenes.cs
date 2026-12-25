using FluentResults;
using KungFood.Application.Menus;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Menus;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Menus;

/// <summary>Menu steps the tests share, through the bus.</summary>
internal static class MenuScenes
{
    public static readonly DateOnly Christmas = new(2026, 12, 25);
    public static readonly TimeOnly Five = new(17, 0);

    public static Task<Result<MenuView>> Make(
        this UseCaseSystem app,
        Caller who,
        string name = "Christmas dinner",
        DateOnly? date = null,
        TimeOnly? time = null,
        int? people = null
    ) =>
        app.Send<Result<MenuView>>(
            new CreateMenu(who, name, date ?? Christmas, time ?? Five, people)
        );

    public static Task<Result<Domain.Recipes.Recipe>> CreateServingRecipeAsync(
        this UseCaseSystem app,
        Caller who,
        string title,
        int amount
    ) =>
        app.Send<Result<Domain.Recipes.Recipe>>(
            new CreateRecipe(
                who,
                title,
                [],
                [],
                Facts: new RecipeFactsInput(new YieldInput(amount, 1, null, null, "servings"))
            )
        );

    public static Task<Result<MenuView>> Put(
        this UseCaseSystem app,
        Caller who,
        MenuView menu,
        Domain.Recipes.Recipe recipe,
        long? numerator = null,
        long? denominator = null
    ) =>
        app.Send<Result<MenuView>>(
            new AddMenuDish(who, menu.Menu.Id, recipe.Id, numerator, denominator)
        );

    public static async Task<MenuView> Read(this UseCaseSystem app, Caller who, MenuView menu) =>
        (await app.Send<Result<MenuView>>(new GetMenu(who, menu.Menu.Id))).Value;

    public static string[] DescribeTimeline(MenuView menu) =>
        [
            .. menu.Timeline.Entries.Select(e =>
                $"{e.At:HH:mm} {e.Kind}{(e.Title is null ? "" : " " + e.Title)}"
            ),
        ];
}
