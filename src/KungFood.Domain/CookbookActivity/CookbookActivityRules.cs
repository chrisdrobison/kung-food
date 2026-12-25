namespace KungFood.Domain.CookbookActivity;

/// <summary>What a cookbook's activity lists, and what is new in it.</summary>
public static class CookbookActivityRules
{
    public const int MaxEntries = 50;

    /// <summary>
    /// The happenings newest first. Saves of one recipe by one person from one household that follow each other in that order are one entry,
    /// at the latest time. Only the first <see cref="MaxEntries"/> are kept.
    /// </summary>
    public static IReadOnlyList<CookbookHappening> GroupIntoEntries(
        IEnumerable<CookbookHappening> happenings
    )
    {
        var joined = new List<CookbookHappening>();
        foreach (
            var happening in happenings
                .OrderByDescending(h => h.At)
                .ThenBy(h => h.Kind)
                .ThenBy(h => h.RecipeId)
                .ThenBy(h => h.AccountId)
                .ThenBy(h => h.HouseholdId)
                .ThenBy(h => h.Comment, StringComparer.Ordinal)
        )
        {
            if (joined.Count > 0 && IsSameRun(joined[^1], happening))
                continue;

            if (joined.Count == MaxEntries)
                break;
            joined.Add(happening);
        }

        return joined;
    }

    /// <summary>
    /// Whether the entry is new for a reader: another household did it, after <paramref name="seenThrough"/> and not before
    /// <paramref name="acceptedAt"/>. Without a mark or an acceptance there is no limit on that side.
    /// </summary>
    public static bool IsNew(
        CookbookHappening entry,
        Guid readerHouseholdId,
        DateTimeOffset? seenThrough,
        DateTimeOffset? acceptedAt
    ) =>
        entry.HouseholdId != readerHouseholdId
        && (seenThrough is null || entry.At > seenThrough)
        && (acceptedAt is null || entry.At >= acceptedAt);

    /// <summary>The recipes with an entry that is new for the reader and says they were added.</summary>
    public static IReadOnlySet<Guid> ListNewlyAddedRecipeIds(
        IEnumerable<(CookbookHappening Entry, bool IsNew)> entries
    ) =>
        entries
            .Where(e => e.IsNew && e.Entry.Kind == CookbookActivityKind.Added)
            .Select(e => e.Entry.RecipeId)
            .ToHashSet();

    private static bool IsSameRun(CookbookHappening kept, CookbookHappening next) =>
        kept.Kind == CookbookActivityKind.Changed
        && next.Kind == CookbookActivityKind.Changed
        && kept.RecipeId == next.RecipeId
        && kept.AccountId == next.AccountId
        && kept.HouseholdId == next.HouseholdId;
}
