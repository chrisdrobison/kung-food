using KungFood.Domain.CookLog;
using KungFood.Domain.Recipes;
using KungFood.Interactors.Eaters;
using KungFood.Repositories;

namespace KungFood.Interactors.Recipes;

/// <summary>What a recipe list says about the household's cooking.</summary>
internal static class RecipeListingCooking
{
    /// <summary>The listings, each with when it was last cooked and each eater's newest verdict.</summary>
    public static async Task<IReadOnlyList<RecipeListing>> AddCookingAsync(
        Guid householdId,
        IReadOnlyList<RecipeListing> listed,
        ICookLogRepository cookLog,
        IHouseholdRepository households,
        IEaterRepository eaters,
        CancellationToken cancellationToken
    )
    {
        var lastCooked = (
            await cookLog.ListLastCookedAsync(householdId, cancellationToken)
        ).ToDictionary(c => c.RecipeId, c => c.LastCookedOn);
        var verdicts = CookLogRules.ListNewestVerdicts(
            await cookLog.ListRecentVerdictsAsync(householdId, cancellationToken),
            await EaterRoster.ReadAsync(householdId, households, eaters, cancellationToken)
        );
        return
        [
            .. listed.Select(r =>
                r with
                {
                    LastCookedOn = lastCooked.TryGetValue(r.Id, out var on) ? on : null,
                    Verdicts = verdicts.GetValueOrDefault(r.Id),
                }
            ),
        ];
    }
}
