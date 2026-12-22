using KungFood.Domain.Eaters;
using KungFood.Repositories;

namespace KungFood.Interactors.Eaters;

internal static class EaterRoster
{
    /// <summary>Everyone who eats in the household now, with the foods each does not eat. Empty when the household is gone.</summary>
    public static async Task<IReadOnlyList<Eater>> ReadAsync(
        Guid householdId,
        IHouseholdRepository households,
        IEaterRepository eaters,
        CancellationToken cancellationToken
    ) =>
        await households.FindAsync(householdId, cancellationToken) is { } household
            ? EaterRules.BuildRoster(
                household,
                await eaters.ListAsync(householdId, cancellationToken)
            )
            : [];
}
