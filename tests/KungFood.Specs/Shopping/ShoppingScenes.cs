using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Application.Shopping;
using KungFood.Domain.Recipes;
using KungFood.Domain.Shopping;
using KungFood.Specs.Eaters;

namespace KungFood.Specs.Shopping;

// What the shopping list specs share.
internal static class ShoppingScenes
{
    public static IngredientLineDraft Line(
        string text,
        long? amount,
        string? unit,
        string? food,
        long denominator = 1
    ) => new(text, amount, amount is null ? null : denominator, unit, food, null);

    public static async Task<Recipe> MakeRecipe(
        SpecSystem system,
        SignedUpAccount who,
        string title,
        params IngredientLineDraft[] lines
    ) =>
        (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(
                    who.Caller,
                    title,
                    [new IngredientGroupDraft(null, [.. lines])],
                    []
                )
            )
        ).Value;

    public static Task<Result<ShoppingListView>> AddRecipe(
        SpecSystem system,
        SignedUpAccount who,
        Recipe recipe,
        long? numerator = null,
        long? denominator = null,
        params Guid[] leftOut
    ) =>
        system.Send<Result<ShoppingListView>>(
            new AddRecipeToShoppingList(who.Caller, recipe.Id, numerator, denominator, leftOut)
        );

    public static Task<Result<ShoppingListView>> AddByHand(
        SpecSystem system,
        SignedUpAccount who,
        string? text,
        string? itemId = null
    ) => system.Send<Result<ShoppingListView>>(new AddShoppingItem(who.Caller, text, itemId));

    public static async Task<ShoppingListView> Listed(SpecSystem system, SignedUpAccount who) =>
        (await system.Send<Result<ShoppingListView>>(new GetShoppingList(who.Caller))).Value;

    public static IReadOnlyList<ShoppingItemView> Items(ShoppingListView view) =>
        [.. view.Aisles.SelectMany(a => a.Items)];

    public static ShoppingItemView ItemFor(ShoppingListView view, string foodId) =>
        Items(view).Single(i => i.Item.FoodId == foodId);

    public static string[] FoodIds(ShoppingListView view) =>
        [.. Items(view).Select(i => i.Item.FoodId ?? "none").Order()];

    public static string[] AisleNames(ShoppingListView view) =>
        [.. view.Aisles.Select(a => a.Aisle?.ToString() ?? "none")];

    public static string[] RecipeTitles(ShoppingItemView item) =>
        [.. item.Item.Contributions.Select(c => c.RecipeTitle ?? "").Order()];
}
