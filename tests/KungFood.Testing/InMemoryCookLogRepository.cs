using KungFood.Domain.CookLog;
using KungFood.Repositories;

namespace KungFood.Testing;

/// <summary>Cook log entries held in memory. An entry reads as absent once its recipe is gone, as the database's cascade makes it.</summary>
public sealed class InMemoryCookLogRepository(IRecipeRepository recipes) : ICookLogRepository
{
    private readonly object _lock = new();
    private readonly List<(Guid Household, CookLogEntry Entry)> _kept = [];

    public async Task<IReadOnlyList<CookLogEntry>> ListAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        await recipes.ExistsAsync(householdId, recipeId, cancellationToken)
            ? Snapshot(householdId).Where(e => e.RecipeId == recipeId).ToList()
            : [];

    public async Task<CookLogEntry?> FindAsync(
        Guid householdId,
        Guid recipeId,
        Guid entryId,
        CancellationToken cancellationToken = default
    ) =>
        (await ListAsync(householdId, recipeId, cancellationToken)).FirstOrDefault(e =>
            e.Id == entryId
        );

    public async Task<IReadOnlyList<CookLogEntry>> ListForPlannedMealsAsync(
        Guid householdId,
        IReadOnlyList<Guid> plannedMealIds,
        CancellationToken cancellationToken = default
    )
    {
        List<CookLogEntry> found = [];
        foreach (
            var entry in Snapshot(householdId)
                .Where(e => e.PlannedMealId is { } id && plannedMealIds.Contains(id))
        )
            if (await recipes.ExistsAsync(householdId, entry.RecipeId, cancellationToken))
                found.Add(entry);
        return found;
    }

    public async Task<IReadOnlyList<RecipeLastCooked>> ListLastCookedAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    )
    {
        List<RecipeLastCooked> last = [];
        foreach (var group in Snapshot(householdId).GroupBy(e => e.RecipeId))
            if (await recipes.ExistsAsync(householdId, group.Key, cancellationToken))
                last.Add(new RecipeLastCooked(group.Key, group.Max(e => e.CookedOn)));
        return last;
    }

    public async Task<IReadOnlyList<RecipeEaterVerdict>> ListLatestVerdictsAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    )
    {
        List<RecipeEaterVerdict> latest = [];
        foreach (var group in Snapshot(householdId).GroupBy(e => e.RecipeId))
        {
            if (!await recipes.ExistsAsync(householdId, group.Key, cancellationToken))
                continue;
            Dictionary<Guid, RecipeEaterVerdict> newest = [];
            foreach (var entry in CookLogRules.NewestFirst(group))
            foreach (var verdict in entry.Verdicts)
                newest.TryAdd(
                    verdict.EaterId,
                    new RecipeEaterVerdict(
                        group.Key,
                        verdict.EaterId,
                        verdict.Verdict,
                        entry.CookedOn
                    )
                );
            latest.AddRange(newest.Values);
        }
        return latest;
    }

    public async Task AddAsync(
        Guid householdId,
        CookLogEntry entry,
        CancellationToken cancellationToken = default
    )
    {
        if (!await recipes.ExistsAsync(householdId, entry.RecipeId, cancellationToken))
            return;

        lock (_lock)
        {
            if (
                entry.PlannedMealId is { } meal
                && _kept.Any(k => k.Household == householdId && k.Entry.PlannedMealId == meal)
            )
                throw new InvalidOperationException(
                    "The planned meal already has an entry, as its unique index makes it."
                );
            _kept.Add((householdId, entry));
        }
    }

    public Task<bool> ReplaceAsync(
        Guid householdId,
        CookLogEntry entry,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
        {
            var at = _kept.FindIndex(k =>
                k.Household == householdId
                && k.Entry.Id == entry.Id
                && k.Entry.RecipeId == entry.RecipeId
            );
            if (at < 0)
                return Task.FromResult(false);
            _kept[at] = (
                householdId,
                _kept[at].Entry with
                {
                    CookedOn = entry.CookedOn,
                    Scale = entry.Scale,
                    Note = entry.Note,
                    Verdicts = entry.Verdicts,
                }
            );
            return Task.FromResult(true);
        }
    }

    public Task<bool> RemoveAsync(
        Guid householdId,
        Guid recipeId,
        Guid entryId,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
            return Task.FromResult(
                _kept.RemoveAll(k =>
                    k.Household == householdId
                    && k.Entry.RecipeId == recipeId
                    && k.Entry.Id == entryId
                ) > 0
            );
    }

    private List<CookLogEntry> Snapshot(Guid householdId)
    {
        lock (_lock)
            return [.. _kept.Where(k => k.Household == householdId).Select(k => k.Entry)];
    }
}
