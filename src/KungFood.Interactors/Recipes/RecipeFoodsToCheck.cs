using KungFood.Domain.Eaters;
using KungFood.Domain.Recipes;
using KungFood.Repositories;

namespace KungFood.Interactors.Recipes;

internal static class RecipeFoodsToCheck
{
    /// <summary>
    /// Reads the matched foods of the named recipes, their linked recipes' foods included, by recipe. Empty, reading nothing, when no
    /// eater excludes a food or no recipe is named.
    /// </summary>
    public static async Task<IReadOnlyDictionary<Guid, IReadOnlyList<LineFood>>> ReadAsync(
        Guid householdId,
        IReadOnlyList<Eater> roster,
        IReadOnlyList<Guid> recipeIds,
        IRecipeRepository recipes,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (recipeIds.Count == 0 || roster.All(e => e.FoodExclusions.Count == 0))
            return new Dictionary<Guid, IReadOnlyList<LineFood>>();
        var lines = await recipes.ListIngredientLinesWithLinkedAsync(
            householdId,
            recipeIds,
            cancellationToken
        );
        return LinkedFoods.IncludeLinkedFoods(
            RecipeFoods.MatchLinesByRecipe(lines, await foods.GetAsync(cancellationToken)),
            lines
        );
    }
}
