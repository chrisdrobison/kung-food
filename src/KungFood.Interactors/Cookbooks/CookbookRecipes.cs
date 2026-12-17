using KungFood.Domain.Cookbooks;
using KungFood.Domain.Recipes;
using KungFood.Repositories;

namespace KungFood.Interactors.Cookbooks;

internal static class CookbookRecipes
{
    /// <summary>The cookbook's recipes in its order, each with its photo, as a recipe list shows them.</summary>
    public static async Task<IReadOnlyList<RecipeListing>> ListAsync(
        Guid householdId,
        Cookbook cookbook,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        var byId = (
            await recipes.ListAsync(householdId, cancellationToken: cancellationToken)
        ).ToDictionary(r => r.Id);
        var photoOf = (await photos.ListAsync(householdId, cancellationToken)).ToDictionary(p =>
            p.RecipeId
        );
        return
        [
            .. cookbook
                .RecipeIds.Where(byId.ContainsKey)
                .Select(id =>
                    photoOf.TryGetValue(id, out var photo)
                        ? byId[id] with
                        {
                            Photo = photo,
                        }
                        : byId[id]
                ),
        ];
    }
}
