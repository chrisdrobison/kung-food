using FluentResults;
using KungFood.Application.Menus;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Menus;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Menus;

[WolverineHandler]
public static class MenusHandlers
{
    public static Task<IReadOnlyList<MenuSummary>> Handle(
        ListMenus query,
        IMenuRepository menus,
        CancellationToken cancellationToken
    ) => menus.ListAsync(query.Caller.HouseholdId, cancellationToken);

    public static async Task<Result<MenuView>> Handle(
        GetMenu query,
        IMenuRepository menus,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        return await menus.FindAsync(householdId, query.MenuId, cancellationToken) is { } menu
            ? Result.Ok(
                await BuildMenuViewAsync(menu, householdId, recipes, photos, cancellationToken)
            )
            : Result.Fail<MenuView>(new NoSuchMenu());
    }

    public static async Task<Result<MenuView>> Handle(
        CreateMenu command,
        IMenuRepository menus,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (MenuRules.CleanName(command.Name) is not { } name)
            return Result.Fail<MenuView>(new MenuNameInvalid(MenuRules.NameMaxLength));
        var menu = MenuRules.Create(Guid.CreateVersion7(), name, command.Date, command.ServeTime);
        if (!await menus.AddAsync(householdId, menu, MenuRules.MaxMenus, cancellationToken))
            return Result.Fail<MenuView>(new TooManyMenus(MenuRules.MaxMenus));
        return Result.Ok(
            await BuildMenuViewAsync(menu, householdId, recipes, photos, cancellationToken)
        );
    }

    public static async Task<Result<MenuView>> Handle(
        UpdateMenu command,
        IMenuRepository menus,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (MenuRules.CleanName(command.Name) is not { } name)
            return Result.Fail<MenuView>(new MenuNameInvalid(MenuRules.NameMaxLength));
        var kept = await menus.UpdateAsync(
            householdId,
            command.MenuId,
            menu => MenuRules.Change(menu, name, command.Date, command.ServeTime),
            cancellationToken
        );
        return kept is null
            ? Result.Fail<MenuView>(new NoSuchMenu())
            : Result.Ok(
                await BuildMenuViewAsync(kept, householdId, recipes, photos, cancellationToken)
            );
    }

    public static async Task<Result> Handle(
        DeleteMenu command,
        IMenuRepository menus,
        CancellationToken cancellationToken
    ) =>
        await menus.RemoveAsync(command.Caller.HouseholdId, command.MenuId, cancellationToken)
            ? Result.Ok()
            : Result.Fail(new NoSuchMenu());

    public static async Task<Result<MenuView>> Handle(
        AddMenuDish command,
        IMenuRepository menus,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            CookLogRules.ParseScale(command.ScaleNumerator, command.ScaleDenominator)
            is not { } scale
        )
            return Result.Fail<MenuView>(new DishScaleInvalid(CookLogRules.ScalePartMax));
        if (
            await recipes.FindAsync(householdId, command.RecipeId, cancellationToken)
            is not { } recipe
        )
            return Result.Fail<MenuView>(new NoSuchRecipe());

        IError? refusal = null;
        var kept = await menus.UpdateAsync(
            householdId,
            command.MenuId,
            menu =>
            {
                refusal = MenuRules.FindAddDishProblem(menu, recipe.Id) switch
                {
                    MenuDishProblem.RecipeOnMenu => new RecipeAlreadyOnMenu(),
                    MenuDishProblem.Full => new MenuFull(MenuRules.MaxDishes),
                    _ => null,
                };
                return refusal is null
                    ? MenuRules.AddDish(
                        menu,
                        new MenuDish(Guid.CreateVersion7(), recipe.Id, recipe.Title, scale)
                    )
                    : null;
            },
            cancellationToken
        );
        return await ToMenuResultAsync(
            kept,
            refusal,
            householdId,
            recipes,
            photos,
            cancellationToken
        );
    }

    public static async Task<Result<MenuView>> Handle(
        UpdateMenuDish command,
        IMenuRepository menus,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            CookLogRules.ParseScale(command.ScaleNumerator, command.ScaleDenominator)
            is not { } scale
        )
            return Result.Fail<MenuView>(new DishScaleInvalid(CookLogRules.ScalePartMax));

        IError? refusal = null;
        var kept = await menus.UpdateAsync(
            householdId,
            command.MenuId,
            menu =>
            {
                var changed = MenuRules.SetScale(menu, command.DishId, scale);
                refusal = changed is null ? new NoSuchDish() : null;
                return changed;
            },
            cancellationToken
        );
        return await ToMenuResultAsync(
            kept,
            refusal,
            householdId,
            recipes,
            photos,
            cancellationToken
        );
    }

    public static async Task<Result<MenuView>> Handle(
        RemoveMenuDish command,
        IMenuRepository menus,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        IError? refusal = null;
        var kept = await menus.UpdateAsync(
            householdId,
            command.MenuId,
            menu =>
            {
                var changed = MenuRules.RemoveDish(menu, command.DishId);
                refusal = changed is null ? new NoSuchDish() : null;
                return changed;
            },
            cancellationToken
        );
        return await ToMenuResultAsync(
            kept,
            refusal,
            householdId,
            recipes,
            photos,
            cancellationToken
        );
    }

    private static async Task<Result<MenuView>> ToMenuResultAsync(
        Menu? kept,
        IError? refusal,
        Guid householdId,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    ) =>
        kept is not null
            ? Result.Ok(
                await BuildMenuViewAsync(kept, householdId, recipes, photos, cancellationToken)
            )
            : Result.Fail<MenuView>(refusal ?? new NoSuchMenu());

    private static async Task<MenuView> BuildMenuViewAsync(
        Menu menu,
        Guid householdId,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        var listings = new Dictionary<Guid, RecipeListing>();
        if (menu.Dishes.Count > 0)
        {
            var photoOf = (await photos.ListAsync(householdId, cancellationToken)).ToDictionary(p =>
                p.RecipeId
            );
            foreach (
                var listing in await recipes.ListAsync(
                    householdId,
                    cancellationToken: cancellationToken
                )
            )
                listings[listing.Id] = listing with
                {
                    Photo = photoOf.GetValueOrDefault(listing.Id),
                };
        }
        return MenuRules.BuildView(menu, listings);
    }
}
