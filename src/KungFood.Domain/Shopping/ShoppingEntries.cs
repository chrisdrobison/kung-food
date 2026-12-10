using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Domain.Shopping;

/// <summary>Turns ingredient lines into entries for the list. The catalogue matches the food by code, never a model.</summary>
public static class ShoppingEntries
{
    /// <summary>
    /// An entry for each ingredient line of the recipe that is not in <paramref name="leftOut"/>, its amount multiplied exactly by
    /// <paramref name="scale"/>.
    /// </summary>
    public static IReadOnlyList<ShoppingEntry> FromRecipe(
        Recipe recipe,
        Rational scale,
        IReadOnlySet<Guid> leftOut,
        FoodCatalogue catalogue
    ) =>
        [
            .. recipe
                .IngredientGroups.SelectMany(g => g.Lines)
                .Where(line => !leftOut.Contains(line.Id))
                .Select(line =>
                    Entry(
                        line.Text,
                        line.Food,
                        line.Quantity,
                        recipe.Id,
                        recipe.Title,
                        scale,
                        catalogue
                    )
                ),
        ];

    /// <summary>The entry for a line typed by hand, read by the ingredient line parser.</summary>
    public static ShoppingEntry FromText(string text, FoodCatalogue catalogue)
    {
        var typed = ShoppingListRules.CleanText(text)!;
        var parsed = IngredientLineParser.Parse(typed);
        return Entry(typed, parsed.Food, parsed.Quantity, null, null, Rational.One, catalogue);
    }

    private static ShoppingEntry Entry(
        string text,
        string? foodText,
        Quantity? quantity,
        Guid? recipeId,
        string? recipeTitle,
        Rational scale,
        FoodCatalogue catalogue
    )
    {
        var food = catalogue.Match(text, foodText);
        var name = food?.Name ?? RecipeFoods.FoodText(text, foodText) ?? text;
        return new ShoppingEntry(
            food?.Id,
            name,
            new ShoppingContribution(
                Guid.CreateVersion7(),
                recipeId,
                recipeTitle,
                text,
                Stated(quantity)?.Scale(scale),
                scale
            )
        );
    }

    // Only an exact amount or a range is kept; "to taste" has no amount and an approximate one is taken as exact.
    private static Quantity? Stated(Quantity? quantity) =>
        quantity switch
        {
            null or { Kind: QuantityKind.ToTaste } => null,
            { Kind: QuantityKind.Approximate } => Quantity.Exact(quantity.Lo, quantity.Unit),
            _ => quantity,
        };
}
