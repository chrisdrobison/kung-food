using KungFood.Domain.Recipes;
using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Web.Tests;

internal sealed class InMemoryRecipes : IRecipeRepository
{
    private readonly Dictionary<(Guid Household, Guid Recipe), Recipe> _kept = [];

    public Task<IReadOnlyList<RecipeListing>> ListAsync(
        Guid householdId,
        IReadOnlyList<string>? tagKeys = null,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<RecipeListing>>([
            .. RecipeTagApproximation
                .Having(
                    _kept.Where(k => k.Key.Household == householdId).Select(k => k.Value),
                    tagKeys
                )
                .Select(r => new RecipeListing(r.Id, r.Title, r.CreatedAt, Tags: r.Tags)),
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
                _kept.Where(k => k.Key.Household == householdId).Select(k => k.Value),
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
                _kept.Where(k => k.Key.Household == householdId).Select(k => k.Value)
            )
        );

    public Task<IReadOnlyList<RecipeFingerprint>> ListFingerprintsAsync(
        Guid householdId,
        int limit,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<RecipeFingerprint>>([
            .. _kept
                .Where(k => k.Key.Household == householdId)
                .Select(k => k.Value)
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

    public Task<bool> ExistsAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(_kept.ContainsKey((householdId, recipeId)));

    public Task<Recipe?> FindAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(_kept.GetValueOrDefault((householdId, recipeId)));

    public Task AddAsync(
        Guid householdId,
        Recipe recipe,
        Guid savedBy,
        CancellationToken cancellationToken = default
    )
    {
        _kept[(householdId, recipe.Id)] = recipe;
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
        if (
            !_kept.TryGetValue((householdId, recipe.Id), out var current)
            || current.Version != expectedVersion
        )
            return Task.FromResult(false);
        _kept[(householdId, recipe.Id)] = recipe;
        return Task.FromResult(true);
    }

    public Task<bool> RemoveAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(_kept.Remove((householdId, recipeId)));

    public Task<IReadOnlyList<RecipeSave>> ListVersionsAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<RecipeSave>>([]);

    public Task<Recipe?> FindVersionAsync(
        Guid householdId,
        Guid recipeId,
        int version,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<Recipe?>(null);
}
