using KungFood.Domain.CookbookActivity;
using KungFood.Domain.Households;
using KungFood.Repositories;

namespace KungFood.Interactors.CookbookActivity;

internal static class CookbookActivityReading
{
    /// <summary>
    /// Reads a cookbook's entries as its activity lists them, each with whether it is new for the caller. Marks nothing as seen.
    /// </summary>
    public static async Task<IReadOnlyList<(CookbookHappening Entry, bool IsNew)>> ReadEntriesAsync(
        Guid ownerHouseholdId,
        Guid cookbookId,
        Caller caller,
        DateTimeOffset? acceptedAt,
        ICookbookActivityRepository activity,
        CancellationToken cancellationToken
    )
    {
        var entries = CookbookActivityRules.GroupIntoEntries(
            await activity.ListHappeningsAsync(
                ownerHouseholdId,
                cookbookId,
                acceptedAt,
                cancellationToken
            )
        );
        var seen = await activity.ListSeenTimesAsync(
            caller.HouseholdId,
            caller.AccountId,
            [cookbookId],
            cancellationToken
        );
        DateTimeOffset? seenThrough = seen.TryGetValue(cookbookId, out var mark) ? mark : null;
        return
        [
            .. entries.Select(entry =>
                (
                    entry,
                    CookbookActivityRules.IsNew(entry, caller.HouseholdId, seenThrough, acceptedAt)
                )
            ),
        ];
    }
}
