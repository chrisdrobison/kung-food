using KungFood.Domain.Recipes;
using KungFood.Repositories;

namespace KungFood.Specs.Recipes;

public sealed class InMemoryRecipeRepository : IRecipeRepository
{
    private readonly List<(Guid HouseholdId, Recipe Recipe)> _kept = [];

    public Task<IReadOnlyList<RecipeListing>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<RecipeListing>>([
            .. _kept
                .Where(k => k.HouseholdId == householdId)
                .Select(k => new RecipeListing(k.Recipe.Id, k.Recipe.Title, k.Recipe.CreatedAt))
                .OrderBy(r => r.Title, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(r => r.Id),
        ]);

    public Task<Recipe?> FindAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            _kept
                .Where(k => k.HouseholdId == householdId && k.Recipe.Id == recipeId)
                .Select(k => k.Recipe)
                .FirstOrDefault()
        );

    public Task AddAsync(
        Guid householdId,
        Recipe recipe,
        CancellationToken cancellationToken = default
    )
    {
        _kept.Add((householdId, recipe));
        return Task.CompletedTask;
    }

    public Task<bool> ReplaceAsync(
        Guid householdId,
        Recipe recipe,
        int expectedVersion,
        CancellationToken cancellationToken = default
    )
    {
        var at = _kept.FindIndex(k =>
            k.HouseholdId == householdId
            && k.Recipe.Id == recipe.Id
            && k.Recipe.Version == expectedVersion
        );
        if (at < 0)
            return Task.FromResult(false);
        _kept[at] = (householdId, recipe);
        return Task.FromResult(true);
    }
}
