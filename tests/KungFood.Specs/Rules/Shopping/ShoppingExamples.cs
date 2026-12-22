using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;
using KungFood.Domain.Shopping;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Shopping;

/// <summary>Builds the lists the shopping rule tests use.</summary>
internal static class ShoppingExamples
{
    public static readonly FoodCatalogue Catalogue = FoodSeed.BuildCatalogue();
    public static readonly DateTimeOffset Noon = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    public static IngredientLine CreateLine(
        string text,
        long? amount,
        Unit? unit,
        string? food,
        long denominator = 1
    ) =>
        new(
            Guid.NewGuid(),
            text,
            amount is null ? null : Quantity.Exact(new Rational(amount.Value, denominator), unit),
            food,
            null
        );

    public static Recipe CreateRecipe(string title, params IngredientLine[] lines) =>
        new(
            Guid.NewGuid(),
            title,
            [new IngredientGroup(Guid.NewGuid(), null, lines)],
            [],
            Noon,
            Noon,
            1
        );

    public static ShoppingEntry CreateTypedEntry(string text) =>
        ShoppingEntries.FromText(text, Catalogue);

    public static ShoppingList CreateListFromTyped(params string[] texts) =>
        ShoppingListRules.Add(ShoppingList.Empty, texts.Select(CreateTypedEntry), Noon);

    public static IReadOnlyList<ShoppingEntry> CreateShoppingEntries(
        Recipe recipe,
        Rational? scale = null,
        params Guid[] leftOut
    ) =>
        ShoppingEntries.FromRecipe(
            recipe,
            scale ?? Rational.One,
            leftOut.ToHashSet(),
            new Dictionary<Guid, Recipe>(),
            Catalogue
        );

    public static IReadOnlyList<ShoppingEntry> CreateShoppingEntries(
        Recipe recipe,
        IEnumerable<Recipe> linked,
        Rational? scale = null,
        params Guid[] leftOut
    ) =>
        ShoppingEntries.FromRecipe(
            recipe,
            scale ?? Rational.One,
            leftOut.ToHashSet(),
            linked.ToDictionary(r => r.Id),
            Catalogue
        );

    public static Recipe WithYield(Recipe recipe, long amount, string unit) =>
        recipe with
        {
            Yield = new RecipeYield(new Rational(amount), null, unit),
        };

    public static IngredientLine LinkLineToRecipe(IngredientLine line, Recipe recipe) =>
        line with
        {
            SubRecipeId = recipe.Id,
            SubRecipeTitle = recipe.Title,
            SubRecipeYield = recipe.Yield,
        };

    public static ShoppingList WithRecipe(ShoppingList list, Recipe recipe) =>
        ShoppingListRules.ReplaceRecipe(list, recipe.Id, CreateShoppingEntries(recipe), Noon);

    public static ShoppingList WithRecipe(
        ShoppingList list,
        Recipe recipe,
        IEnumerable<Recipe> linked
    ) =>
        ShoppingListRules.ReplaceRecipe(
            list,
            recipe.Id,
            CreateShoppingEntries(recipe, linked),
            Noon
        );

    public static string[] GetFoodIds(ShoppingList list) =>
        [.. list.Items.Select(i => i.FoodId ?? "none").Order()];
}
