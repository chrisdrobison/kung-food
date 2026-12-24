using KungFood.Domain.Cookbooks;
using KungFood.Domain.RecipePhotos;
using KungFood.Repositories;

namespace KungFood.Interactors.Cookbooks;

/// <summary>Reads the pictures of cookbooks of one household.</summary>
internal static class CookbookCoverReading
{
    /// <summary>
    /// Each cookbook's cover by cookbook id, in the same two queries however many cookbooks there are; an empty cookbook has none.
    /// </summary>
    public static async Task<IReadOnlyDictionary<Guid, CookbookCover>> ReadCoversAsync(
        Guid householdId,
        IReadOnlyList<Cookbook> cookbooks,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        if (cookbooks.All(c => c.RecipeIds.Count == 0))
            return new Dictionary<Guid, CookbookCover>();

        var photoOf = (await photos.ListAsync(householdId, cancellationToken)).ToDictionary(p =>
            p.RecipeId
        );
        var ready = photoOf
            .Values.Where(p => p.State == RecipePhotoState.Ready)
            .Select(p => p.RecipeId)
            .ToHashSet();
        var picked = new Dictionary<Guid, CoverPick>();
        foreach (var cookbook in cookbooks)
            if (
                CookbookCovers.PickCover(cookbook.CoverRecipeId, cookbook.RecipeIds, ready) is
                { } pick
            )
                picked[cookbook.Id] = pick;

        var titles = await recipes.ListTitlesByIdsAsync(
            householdId,
            [.. picked.Values.Select(p => p.RecipeId).Distinct()],
            cancellationToken
        );
        return picked
            .Where(p => titles.ContainsKey(p.Value.RecipeId))
            .ToDictionary(
                p => p.Key,
                p => new CookbookCover(
                    p.Value.RecipeId,
                    titles[p.Value.RecipeId],
                    photoOf.GetValueOrDefault(p.Value.RecipeId),
                    p.Value.Chosen
                )
            );
    }
}
