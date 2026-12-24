using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Pantry;

/// <summary>Which of a household's recipes use one pantry item.</summary>
public static class PantryStockRecipes
{
    /// <summary>The most recipes answered for one item.</summary>
    public const int RecipesMax = 20;

    /// <summary>
    /// The recipes with a line that uses the stock: a line the catalogue reads as its food, or for an own item a line the catalogue
    /// does not know that has the item's words. Fewest to buy first, then fewest substitutes, then by title and id.
    /// </summary>
    public static IReadOnlyList<PantryStockRecipe> ChooseRecipes(
        PantryStock stock,
        HouseholdPantry pantry,
        IReadOnlyList<RecipeLineText> lines,
        IReadOnlyList<RecipeListing> recipes,
        FoodCatalogue catalogue,
        Substitutes substitutes
    )
    {
        var ownKeys = stock.OwnName is { } words
            ? new HashSet<string> { FoodKey.BuildFoodKey(words) }
            : [];

        bool IsUsedBy(RecipeLineText line) =>
            catalogue.Match(line.Text, line.Food) is { } food
                ? food.Id == stock.FoodId
                : PantryRules.IsCoveredByOwnItem(line.Text, line.Food, ownKeys);

        var used = lines
            .Where(l => !string.IsNullOrWhiteSpace(l.Text) && IsUsedBy(l))
            .Select(l => l.RecipeId)
            .ToHashSet();
        var shortfalls = PantryRecipeFits
            .AssessRecipes(
                lines.Where(l => used.Contains(l.RecipeId)),
                catalogue,
                PantryRules.FindOnHandFoods(pantry),
                PantryRules.FindOutOfStockFoods(pantry),
                substitutes,
                new Dictionary<string, DateOnly>(),
                PantryRules.FindOnHandOwnKeys(pantry)
            )
            .Recipes.ToDictionary(r => r.RecipeId);
        return
        [
            .. recipes
                .Where(r => shortfalls.ContainsKey(r.Id))
                .Select(r => new PantryStockRecipe(r, shortfalls[r.Id]))
                .OrderBy(r => r.Shortfall.Missing.Count + r.Shortfall.Unrecognised)
                .ThenBy(r => r.Shortfall.Substituted.Count)
                .ThenBy(r => r.Listing.Title, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.Listing.Id)
                .Take(RecipesMax),
        ];
    }
}
