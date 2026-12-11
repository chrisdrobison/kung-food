using KungFood.Domain.Recipes;
using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Specs.Recipes;

public sealed class InMemoryRecipeRepository : IRecipeRepository
{
    private readonly List<(Guid HouseholdId, Recipe Recipe)> _kept = [];
    private readonly List<(Guid HouseholdId, Guid SavedBy, Recipe Snapshot)> _versions = [];

    public Task<IReadOnlyList<RecipeListing>> ListAsync(
        Guid householdId,
        IReadOnlyList<string>? tagKeys = null,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<RecipeListing>>([
            .. RecipeTagApproximation
                .Having(
                    _kept.Where(k => k.HouseholdId == householdId).Select(k => k.Recipe),
                    tagKeys
                )
                .Select(r => new RecipeListing(r.Id, r.Title, r.CreatedAt, Tags: r.Tags))
                .OrderBy(r => r.Title, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(r => r.Id),
        ]);

    public Task<IReadOnlyList<RecipeListing>> SearchAsync(
        Guid householdId,
        string text,
        int limit,
        IReadOnlyList<string>? tagKeys = null,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            RecipeSearchApproximation.Search(
                _kept.Where(k => k.HouseholdId == householdId).Select(k => k.Recipe),
                text,
                limit,
                tagKeys
            )
        );

    public Task<IReadOnlyList<RecipeTagCount>> ListTagsAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            RecipeTagApproximation.Count(
                _kept.Where(k => k.HouseholdId == householdId).Select(k => k.Recipe)
            )
        );

    public Task<IReadOnlyList<RecipeFingerprint>> ListFingerprintsAsync(
        Guid householdId,
        int limit,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<RecipeFingerprint>>([
            .. _kept
                .Where(k => k.HouseholdId == householdId)
                .Select(k => k.Recipe)
                .OrderByDescending(r => r.CreatedAt)
                .Take(limit)
                .Select(r => new RecipeFingerprint(
                    r.Id,
                    r.Title,
                    r.Provenance?.SourceUrl,
                    [
                        .. r
                            .IngredientGroups.SelectMany(g => g.Lines)
                            .Select(l => l.Food)
                            .OfType<string>(),
                    ]
                )),
        ]);

    public Task<IReadOnlyList<RecipeLineText>> ListIngredientLinesAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<RecipeLineText>>([
            .. _kept
                .Where(k => k.HouseholdId == householdId)
                .SelectMany(k =>
                    k.Recipe.IngredientGroups.SelectMany(g => g.Lines)
                        .Select(l => new RecipeLineText(k.Recipe.Id, l.Id, l.Text, l.Food))
                ),
        ]);

    public async Task<IReadOnlyList<RecipeLineText>> ListIngredientLinesOfAsync(
        Guid householdId,
        IReadOnlyCollection<Guid> recipeIds,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (await ListIngredientLinesAsync(householdId, cancellationToken)).Where(l =>
                recipeIds.Contains(l.RecipeId)
            ),
        ];

    public Task<bool> ExistsAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(_kept.Any(k => k.HouseholdId == householdId && k.Recipe.Id == recipeId));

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
        Guid savedBy,
        CancellationToken cancellationToken = default
    )
    {
        _kept.Add((householdId, recipe));
        _versions.Add((householdId, savedBy, recipe));
        return Task.CompletedTask;
    }

    public Task<bool> ReplaceAsync(
        Guid householdId,
        Recipe recipe,
        int expectedVersion,
        Guid savedBy,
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
        _versions.Add((householdId, savedBy, recipe));
        return Task.FromResult(true);
    }

    public Task<bool> RemoveAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    )
    {
        var removed =
            _kept.RemoveAll(k => k.HouseholdId == householdId && k.Recipe.Id == recipeId) > 0;
        _versions.RemoveAll(v => v.HouseholdId == householdId && v.Snapshot.Id == recipeId);
        return Task.FromResult(removed);
    }

    public Task<IReadOnlyList<RecipeSave>> ListVersionsAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<RecipeSave>>([
            .. _versions
                .Where(v => v.HouseholdId == householdId && v.Snapshot.Id == recipeId)
                .Select(v => new RecipeSave(v.Snapshot.Version, v.SavedBy, v.Snapshot.UpdatedAt))
                .OrderByDescending(v => v.Version),
        ]);

    public Task<Recipe?> FindVersionAsync(
        Guid householdId,
        Guid recipeId,
        int version,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            _versions
                .Where(v =>
                    v.HouseholdId == householdId
                    && v.Snapshot.Id == recipeId
                    && v.Snapshot.Version == version
                )
                .Select(v => v.Snapshot)
                .FirstOrDefault()
        );
}
