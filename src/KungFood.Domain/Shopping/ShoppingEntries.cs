using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Domain.Shopping;

/// <summary>Turns ingredient lines into list entries, matching foods against the catalogue.</summary>
public static class ShoppingEntries
{
    /// <summary>
    /// Builds an entry for each line of the recipe not in <paramref name="leftOut"/>, scaled exactly. A line that links a recipe in
    /// <paramref name="linked"/> gives that recipe's lines instead, one level only, less those in <paramref name="leftOut"/>.
    /// </summary>
    public static IReadOnlyList<ShoppingEntry> FromRecipe(
        Recipe recipe,
        Rational scale,
        IReadOnlySet<Guid> leftOut,
        IReadOnlyDictionary<Guid, Recipe> linked,
        FoodCatalogue catalogue
    ) =>
        [
            .. recipe
                .IngredientGroups.SelectMany(g => g.Lines)
                .Where(line => !leftOut.Contains(line.Id))
                .SelectMany(line =>
                    FindLinkedRecipe(line, linked) is { } inner
                        ? inner
                            .IngredientGroups.SelectMany(g => g.Lines)
                            .Where(l => !leftOut.Contains(l.Id))
                            .Select(l =>
                                CreateOwnEntry(
                                    l,
                                    recipe,
                                    scale * line.SubRecipeScale!.Value,
                                    catalogue
                                )
                            )
                        : [CreateOwnEntry(line, recipe, scale, catalogue)]
                ),
        ];

    /// <summary>The recipe whose lines stand for this one: the line links to it with a factor and it is among <paramref name="linked"/>.</summary>
    internal static Recipe? FindLinkedRecipe(
        IngredientLine line,
        IReadOnlyDictionary<Guid, Recipe> linked
    ) =>
        line is { SubRecipeId: { } id, SubRecipeScale: not null }
            ? linked.GetValueOrDefault(id)
            : null;

    private static ShoppingEntry CreateOwnEntry(
        IngredientLine line,
        Recipe recipe,
        Rational scale,
        FoodCatalogue catalogue
    ) =>
        CreateEntry(
            line.Text,
            line.Food,
            line.Quantity,
            recipe.Id,
            recipe.Title,
            scale,
            catalogue
        ) with
        {
            LineId = line.Id,
        };

    /// <summary>The entry for a line typed by hand, read by the ingredient line parser.</summary>
    public static ShoppingEntry FromText(string text, FoodCatalogue catalogue)
    {
        var typed = ShoppingListRules.CleanText(text)!;
        var parsed = IngredientLineParser.Parse(typed);
        return CreateEntry(
            typed,
            parsed.Food,
            parsed.Quantity,
            null,
            null,
            Rational.One,
            catalogue
        );
    }

    private static ShoppingEntry CreateEntry(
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
        var name = food?.Name ?? RecipeFoods.ReadFoodText(text, foodText) ?? text;
        return new ShoppingEntry(
            food?.Id,
            name,
            new ShoppingContribution(
                Guid.CreateVersion7(),
                recipeId,
                recipeTitle,
                text,
                KeepStatedAmount(quantity)?.Scale(scale),
                scale
            )
        );
    }

    /// <summary>Keeps an exact amount or a range, taking an approximate amount as exact; drops "to taste".</summary>
    private static Quantity? KeepStatedAmount(Quantity? quantity) =>
        quantity switch
        {
            null or { Kind: QuantityKind.ToTaste } => null,
            { Kind: QuantityKind.Approximate } => Quantity.Exact(quantity.Lo, quantity.Unit),
            _ => quantity,
        };
}
