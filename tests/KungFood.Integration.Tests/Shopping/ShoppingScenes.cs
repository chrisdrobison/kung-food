using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Application.Shopping;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Domain.Shopping;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Shopping;

/// <summary>Shopping list steps the tests share, through the bus.</summary>
internal static class ShoppingScenes
{
    public static IngredientLineInput CreateLine(
        string text,
        long? amount,
        string? unit,
        string? food,
        long denominator = 1
    ) => new(text, amount, amount is null ? null : denominator, unit, food, null);

    public static async Task<Recipe> MakeRecipe(
        this UseCaseSystem app,
        Caller who,
        string title,
        params IngredientLineInput[] lines
    ) =>
        (
            await app.Send<Result<Recipe>>(
                new CreateRecipe(who, title, [new IngredientGroupInput(null, [.. lines])], [])
            )
        ).Value;

    public static async Task<Recipe> MakeDough(this UseCaseSystem app, Caller who) =>
        (
            await app.Send<Result<Recipe>>(
                new CreateRecipe(
                    who,
                    "Pizza dough",
                    [
                        new IngredientGroupInput(
                            null,
                            [CreateLine("500 g flour", 500, "g", "flour")]
                        ),
                    ],
                    [],
                    Facts: new RecipeFactsInput(new YieldInput(4, 1, null, null, "cups"))
                )
            )
        ).Value;

    public static async Task<Recipe> MakePizzaOn(
        this UseCaseSystem app,
        Caller who,
        Recipe dough
    ) =>
        (
            await app.Send<Result<Recipe>>(
                new CreateRecipe(
                    who,
                    "Pizza Margherita",
                    [
                        new IngredientGroupInput(
                            null,
                            [
                                new IngredientLineInput(
                                    "2 cups pizza dough",
                                    2,
                                    1,
                                    "cup",
                                    "pizza dough",
                                    null,
                                    SubRecipeId: dough.Id
                                ),
                            ]
                        ),
                    ],
                    []
                )
            )
        ).Value;

    public static Task<Result<ShoppingListView>> AddRecipe(
        this UseCaseSystem app,
        Caller who,
        Recipe recipe,
        long? numerator = null,
        long? denominator = null,
        params Guid[] leftOut
    ) =>
        app.Send<Result<ShoppingListView>>(
            new AddRecipeToShoppingList(who, recipe.Id, numerator, denominator, leftOut)
        );

    public static Task<Result<ShoppingListView>> AddByHand(
        this UseCaseSystem app,
        Caller who,
        string? text,
        string? itemId = null
    ) => app.Send<Result<ShoppingListView>>(new AddShoppingItem(who, text, itemId));

    public static Task<Result<ShoppingListView>> Check(
        this UseCaseSystem app,
        Caller who,
        ShoppingItem item,
        bool isChecked = true
    ) => app.Send<Result<ShoppingListView>>(new SetShoppingItemChecked(who, item.Id, isChecked));

    public static async Task<ShoppingListView> GetShoppingListAsync(
        this UseCaseSystem app,
        Caller who
    ) => (await app.Send<Result<ShoppingListView>>(new GetShoppingList(who))).Value;

    public static IReadOnlyList<ShoppingItemView> GetItems(this ShoppingListView view) =>
        [.. view.Aisles.SelectMany(a => a.Items)];

    public static ShoppingItemView FindItem(this ShoppingListView view, string foodId) =>
        view.GetItems().Single(i => i.Item.FoodId == foodId);

    public static string[] GetFoodIds(this ShoppingListView view) =>
        [.. view.GetItems().Select(i => i.Item.FoodId ?? "none").Order()];

    public static string[] GetRecipeTitles(this ShoppingItemView item) =>
        [.. item.Item.Contributions.Select(c => c.RecipeTitle ?? "").Order()];
}
