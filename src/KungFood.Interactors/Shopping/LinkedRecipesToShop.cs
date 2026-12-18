using KungFood.Domain.Recipes;
using KungFood.Repositories;

namespace KungFood.Interactors.Shopping;

internal static class LinkedRecipesToShop
{
    /// <summary>The recipes of the household that lines with a factor link to, each read once. A recipe that cannot be read is left out.</summary>
    public static async Task<IReadOnlyDictionary<Guid, Recipe>> ReadAsync(
        IRecipeRepository recipes,
        Guid householdId,
        IEnumerable<Recipe> shopped,
        CancellationToken cancellationToken
    )
    {
        var found = new Dictionary<Guid, Recipe>();
        var ids = shopped
            .SelectMany(r => r.IngredientGroups)
            .SelectMany(g => g.Lines)
            .Where(l => l.SubRecipeScale is not null)
            .Select(l => l.SubRecipeId)
            .OfType<Guid>()
            .Distinct();
        foreach (var id in ids)
            if (await recipes.FindAsync(householdId, id, cancellationToken) is { } recipe)
                found[id] = recipe;
        return found;
    }
}
