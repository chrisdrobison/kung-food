using KungFood.Domain.Cookbooks;
using KungFood.Repositories;

namespace KungFood.Interactors.Cookbooks;

/// <summary>Reads what a list shows of a household's own cookbooks.</summary>
internal static class CookbookListingReading
{
    /// <summary>
    /// The listing of each cookbook, in the order given, with its cover and the households that have accepted it, in the same number of
    /// queries however many cookbooks there are.
    /// </summary>
    public static async Task<IReadOnlyList<CookbookListing>> ReadListingsAsync(
        Guid householdId,
        IReadOnlyList<Cookbook> cookbooks,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookbookShareRepository shares,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    )
    {
        var covers = await CookbookCoverReading.ReadCoversAsync(
            householdId,
            cookbooks,
            recipes,
            photos,
            cancellationToken
        );
        var readers = await shares.ListAcceptedReadersAsync(householdId, cancellationToken);
        var names = await households.ListNamesByIdsAsync(
            [.. readers.Select(r => r.HouseholdId).Distinct()],
            cancellationToken
        );
        var readersOf = readers.ToLookup(r => r.CookbookId, r => r.HouseholdId);
        return
        [
            .. cookbooks.Select(c => new CookbookListing(
                c.Id,
                c.Name,
                c.Description,
                c.RecipeIds.Count
            )
            {
                Colour = c.Colour,
                Cover = covers.GetValueOrDefault(c.Id),
                SharedWith =
                [
                    .. readersOf[c.Id]
                        .Where(names.ContainsKey)
                        .Select(id => names[id])
                        .Order(StringComparer.InvariantCultureIgnoreCase),
                ],
            }),
        ];
    }
}
