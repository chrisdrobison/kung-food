using KungFood.Domain.Cookbooks;
using KungFood.Repositories;

namespace KungFood.Testing;

/// <summary>
/// Cookbooks held in memory. A recipe reads as absent from every cookbook once it is gone, as the database's cascade makes it,
/// and a name key is unique in a household, as its index makes it.
/// </summary>
public sealed class InMemoryCookbookRepository(IRecipeRepository recipes) : ICookbookRepository
{
    private readonly object _lock = new();
    private readonly List<(Guid Household, Cookbook Cookbook)> _kept = [];

    public async Task<IReadOnlyList<CookbookListing>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    )
    {
        List<CookbookListing> listed = [];
        foreach (var cookbook in Snapshot(householdId))
            listed.Add(
                new CookbookListing(
                    cookbook.Id,
                    cookbook.Name,
                    cookbook.Description,
                    (await Present(householdId, cookbook.RecipeIds, cancellationToken)).Count
                )
            );
        return
        [
            .. listed
                .OrderBy(c => c.Name, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(c => c.Id),
        ];
    }

    public async Task<Cookbook?> FindAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    ) =>
        Snapshot(householdId).FirstOrDefault(c => c.Id == cookbookId) is { } cookbook
            ? cookbook with
            {
                RecipeIds = await Present(householdId, cookbook.RecipeIds, cancellationToken),
            }
            : null;

    public Task<Guid?> FindIdByNameKeyAsync(
        Guid householdId,
        string nameKey,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(Snapshot(householdId).FirstOrDefault(c => c.NameKey == nameKey)?.Id);

    public Task<bool> AddAsync(
        Guid householdId,
        Cookbook cookbook,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
        {
            if (
                _kept.Any(k => k.Household == householdId && k.Cookbook.NameKey == cookbook.NameKey)
            )
                return Task.FromResult(false);
            _kept.Add((householdId, cookbook));
            return Task.FromResult(true);
        }
    }

    public Task<bool> UpdateDetailsAsync(
        Guid householdId,
        Cookbook cookbook,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
        {
            var at = _kept.FindIndex(k =>
                k.Household == householdId && k.Cookbook.Id == cookbook.Id
            );
            if (
                at < 0
                || _kept.Any(k =>
                    k.Household == householdId
                    && k.Cookbook.Id != cookbook.Id
                    && k.Cookbook.NameKey == cookbook.NameKey
                )
            )
                return Task.FromResult(false);
            _kept[at] = (
                householdId,
                _kept[at].Cookbook with
                {
                    Name = cookbook.Name,
                    Description = cookbook.Description,
                    UpdatedAt = cookbook.UpdatedAt,
                }
            );
            return Task.FromResult(true);
        }
    }

    public Task<bool> RemoveAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
            return Task.FromResult(
                _kept.RemoveAll(k => k.Household == householdId && k.Cookbook.Id == cookbookId) > 0
            );
    }

    public async Task AddRecipeAsync(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    )
    {
        if (!await recipes.ExistsAsync(householdId, recipeId, cancellationToken))
            return;

        Change(householdId, cookbookId, at, ids =>
            ids.Contains(recipeId) ? ids : [.. ids, recipeId]
        );
    }

    public Task RemoveRecipeAsync(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    )
    {
        Change(householdId, cookbookId, at, ids => [.. ids.Where(id => id != recipeId)]);
        return Task.CompletedTask;
    }

    public Task SetOrderAsync(
        Guid householdId,
        Guid cookbookId,
        IReadOnlyList<Guid> recipeIds,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    )
    {
        Change(
            householdId,
            cookbookId,
            at,
            ids => [.. recipeIds, .. ids.Except(recipeIds)],
            alwaysStamp: true
        );
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<CookbookRef>> ListForRecipeAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        await recipes.ExistsAsync(householdId, recipeId, cancellationToken)
            ?
            [
                .. Snapshot(householdId)
                    .Where(c => c.RecipeIds.Contains(recipeId))
                    .OrderBy(c => c.Name, StringComparer.InvariantCultureIgnoreCase)
                    .ThenBy(c => c.Id)
                    .Select(c => new CookbookRef(c.Id, c.Name)),
            ]
            : [];

    private List<Cookbook> Snapshot(Guid householdId)
    {
        lock (_lock)
            return [.. _kept.Where(k => k.Household == householdId).Select(k => k.Cookbook)];
    }

    private void Change(
        Guid householdId,
        Guid cookbookId,
        DateTimeOffset at,
        Func<IReadOnlyList<Guid>, IReadOnlyList<Guid>> change,
        bool alwaysStamp = false
    )
    {
        lock (_lock)
        {
            var index = _kept.FindIndex(k =>
                k.Household == householdId && k.Cookbook.Id == cookbookId
            );
            if (index < 0)
                return;

            var changed = change(_kept[index].Cookbook.RecipeIds);
            if (!alwaysStamp && changed.SequenceEqual(_kept[index].Cookbook.RecipeIds))
                return;

            _kept[index] = (
                householdId,
                _kept[index].Cookbook with
                {
                    RecipeIds = changed,
                    UpdatedAt = at,
                }
            );
        }
    }

    private async Task<IReadOnlyList<Guid>> Present(
        Guid householdId,
        IReadOnlyList<Guid> recipeIds,
        CancellationToken cancellationToken
    )
    {
        List<Guid> present = [];
        foreach (var id in recipeIds)
            if (await recipes.ExistsAsync(householdId, id, cancellationToken))
                present.Add(id);
        return present;
    }
}
