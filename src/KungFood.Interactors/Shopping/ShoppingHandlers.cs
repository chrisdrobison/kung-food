using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Application.Shopping;
using KungFood.Domain.CookLog;
using KungFood.Domain.Households;
using KungFood.Domain.Live;
using KungFood.Domain.Shopping;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Shopping;

[WolverineHandler]
public static class ShoppingHandlers
{
    public static async Task<Result<ShoppingListView>> Handle(
        GetShoppingList query,
        IShoppingListRepository lists,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        Result.Ok(
            ShoppingListRules.BuildView(
                await lists.GetAsync(query.Caller.HouseholdId, cancellationToken),
                await foods.GetAsync(cancellationToken)
            )
        );

    public static async Task<Result<ShoppingListView>> Handle(
        AddRecipeToShoppingList command,
        IShoppingListRepository lists,
        ILiveNotices notices,
        IRecipeRepository recipes,
        IFoodCatalogue foods,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            CookLogRules.ParseScale(command.ScaleNumerator, command.ScaleDenominator)
            is not { } scale
        )
            return Result.Fail<ShoppingListView>(
                new ShoppingScaleInvalid(CookLogRules.ScalePartMax)
            );
        if (
            await recipes.FindAsync(householdId, command.RecipeId, cancellationToken)
            is not { } recipe
        )
            return Result.Fail<ShoppingListView>(new NoSuchRecipe());

        var catalogue = await foods.GetAsync(cancellationToken);
        var entries = ShoppingEntries.FromRecipe(
            recipe,
            scale,
            command.LeftOut.ToHashSet(),
            await LinkedRecipesToShop.ReadAsync(recipes, householdId, [recipe], cancellationToken),
            catalogue
        );
        var now = clock.GetUtcNow();
        var kept = await lists.UpdateAsync(
            householdId,
            list => ShoppingListRules.ReplaceRecipe(list, recipe.Id, entries, now),
            cancellationToken
        );
        await notices.NotifyChangedAsync(
            householdId,
            LiveEntity.ShoppingList,
            kept!.Version,
            cancellationToken
        );
        return Result.Ok(ShoppingListRules.BuildView(kept, catalogue));
    }

    public static async Task<Result<ShoppingListView>> Handle(
        AddShoppingItem command,
        IShoppingListRepository lists,
        ILiveNotices notices,
        IFoodCatalogue foods,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        Guid? itemId = null;
        if (command.ItemId is not null)
        {
            if (!Guid.TryParse(command.ItemId, out var parsed) || parsed == Guid.Empty)
                return Result.Fail<ShoppingListView>(new ShoppingItemIdInvalid());
            itemId = parsed;
        }
        if (ShoppingListRules.FindTextProblem(command.Text) is { } problem)
            return Result.Fail<ShoppingListView>(
                new ShoppingTextInvalid(problem, ShoppingListRules.TextMaxLength)
            );

        var catalogue = await foods.GetAsync(cancellationToken);
        var entry = ShoppingEntries.FromText(command.Text!, catalogue);
        var now = clock.GetUtcNow();
        var kept = await lists.UpdateAsync(
            command.Caller.HouseholdId,
            list =>
                itemId is { } id
                    ? ShoppingListRules.AddOnce(list, id, entry, now)
                    : ShoppingListRules.Add(list, [entry], now),
            cancellationToken
        );
        if (kept is null)
            return Result.Ok(
                ShoppingListRules.BuildView(
                    await lists.GetAsync(command.Caller.HouseholdId, cancellationToken),
                    catalogue
                )
            );
        await notices.NotifyChangedAsync(
            command.Caller.HouseholdId,
            LiveEntity.ShoppingList,
            kept!.Version,
            cancellationToken
        );
        return Result.Ok(ShoppingListRules.BuildView(kept, catalogue));
    }

    public static Task<Result<ShoppingListView>> Handle(
        SetShoppingItemChecked command,
        IShoppingListRepository lists,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            list => ShoppingListRules.SetChecked(list, command.ItemId, command.Checked),
            new NoSuchShoppingItem(),
            lists,
            notices,
            foods,
            cancellationToken
        );

    public static Task<Result<ShoppingListView>> Handle(
        ChangeShoppingItemAmount command,
        IShoppingListRepository lists,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ShoppingListRules.TryParseAmount(
            command.Numerator,
            command.Denominator,
            command.ToNumerator,
            command.ToDenominator,
            command.Unit,
            out var amount
        )
            ? ChangeAsync(
                command.Caller,
                list => ShoppingListRules.ChangeAmount(list, command.ItemId, amount),
                new NoSuchShoppingItem(),
                lists,
                notices,
                foods,
                cancellationToken
            )
            : Task.FromResult(Result.Fail<ShoppingListView>(new ShoppingAmountInvalid()));

    public static Task<Result<ShoppingListView>> Handle(
        DeleteShoppingItem command,
        IShoppingListRepository lists,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            list => ShoppingListRules.Delete(list, command.ItemId),
            new NoSuchShoppingItem(),
            lists,
            notices,
            foods,
            cancellationToken
        );

    public static Task<Result<ShoppingListView>> Handle(
        RemoveRecipeFromShoppingList command,
        IShoppingListRepository lists,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            list =>
                ShoppingListRules.HasRecipe(list, command.RecipeId)
                    ? ShoppingListRules.WithoutRecipe(list, command.RecipeId)
                    : null,
            new RecipeNotOnShoppingList(),
            lists,
            notices,
            foods,
            cancellationToken
        );

    public static Task<Result<ShoppingListView>> Handle(
        ClearCheckedShoppingItems command,
        IShoppingListRepository lists,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            ShoppingListRules.ClearChecked,
            new NoSuchShoppingItem(),
            lists,
            notices,
            foods,
            cancellationToken
        );

    public static async Task<Result<ShoppingListUpdate>> Handle(
        UpdateShoppingList command,
        IShoppingListRepository lists,
        ILiveNotices notices,
        IFoodCatalogue foods,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (command.Changes.Count is 0 or > ShoppingBatch.MaxChanges)
            return Result.Fail<ShoppingListUpdate>(new ShoppingBatchSizeInvalid());

        var catalogue = await foods.GetAsync(cancellationToken);
        if (!command.Confirm && ShoppingBatch.HasRemoval(command.Changes))
        {
            var current = await lists.GetAsync(householdId, cancellationToken);
            return Result.Ok(
                new ShoppingListUpdate(
                    false,
                    [],
                    ShoppingBatch.FindItemsToRemove(current, command.Changes),
                    ShoppingListRules.BuildView(current, catalogue)
                )
            );
        }

        IReadOnlyList<ShoppingChangeOutcome> outcomes = [];
        var now = clock.GetUtcNow();
        var kept = await lists.UpdateAsync(
            householdId,
            list =>
            {
                var applied = ShoppingBatch.Apply(list, command.Changes, catalogue, now);
                outcomes = applied.Outcomes;
                return applied.Outcomes.Any(o =>
                    o.Status
                        is ShoppingChangeStatus.Added
                            or ShoppingChangeStatus.AddedToExisting
                            or ShoppingChangeStatus.Removed
                            or ShoppingChangeStatus.Checked
                            or ShoppingChangeStatus.Unchecked
                )
                    ? applied.List
                    : null;
            },
            cancellationToken
        );
        if (kept is null)
            return Result.Ok(
                new ShoppingListUpdate(
                    true,
                    outcomes,
                    [],
                    ShoppingListRules.BuildView(
                        await lists.GetAsync(householdId, cancellationToken),
                        catalogue
                    )
                )
            );

        await notices.NotifyChangedAsync(
            householdId,
            LiveEntity.ShoppingList,
            kept.Version,
            cancellationToken
        );
        return Result.Ok(
            new ShoppingListUpdate(true, outcomes, [], ShoppingListRules.BuildView(kept, catalogue))
        );
    }

    /// <summary>Applies a change to the shopping list; returns <paramref name="refusal"/> when nothing changes.</summary>
    private static async Task<Result<ShoppingListView>> ChangeAsync(
        Caller caller,
        Func<ShoppingList, ShoppingList?> change,
        Error refusal,
        IShoppingListRepository lists,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var kept = await lists.UpdateAsync(caller.HouseholdId, change, cancellationToken);
        if (kept is null)
            return Result.Fail<ShoppingListView>(refusal);

        await notices.NotifyChangedAsync(
            caller.HouseholdId,
            LiveEntity.ShoppingList,
            kept.Version,
            cancellationToken
        );
        return Result.Ok(
            ShoppingListRules.BuildView(kept, await foods.GetAsync(cancellationToken))
        );
    }
}
