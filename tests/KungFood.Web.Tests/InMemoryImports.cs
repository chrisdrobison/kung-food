using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.Web.Tests;

internal sealed class InMemoryImports : IImportRepository
{
    private readonly Dictionary<(Guid Household, Guid Import), Import> _kept = [];

    public int Count => _kept.Count;

    public Task AddAsync(
        Guid householdId,
        Import import,
        CancellationToken cancellationToken = default
    )
    {
        _kept[(householdId, import.Id)] = import;
        return Task.CompletedTask;
    }

    public Task<Import?> FindAsync(
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(_kept.GetValueOrDefault((householdId, importId)));

    public Task<Import?> FindByRecipeAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            _kept
                .Where(k =>
                    k.Key.Household == householdId
                    && k.Value is { Status: ImportStatus.Saved } saved
                    && saved.RecipeId == recipeId
                )
                .Select(k => k.Value)
                .FirstOrDefault()
        );

    public Task<bool> MarkFetchedAsync(
        Guid householdId,
        Guid importId,
        PageSnapshot snapshot,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<bool> MarkDraftedAsync(
        Guid householdId,
        Guid importId,
        ImportDraft draft,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<bool> MarkFailedAsync(
        Guid householdId,
        Guid importId,
        ImportFailure failure,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<bool> MarkRecipeDeletedAsync(
        Guid householdId,
        Guid importId,
        Guid recipeDeletedBy,
        DateTimeOffset recipeDeletedAt,
        CancellationToken cancellationToken = default
    )
    {
        if (
            !_kept.TryGetValue((householdId, importId), out var import)
            || import.Status != ImportStatus.Saved
        )
            return Task.FromResult(false);
        _kept[(householdId, importId)] = import with
        {
            Status = ImportStatus.RecipeDeleted,
            Snapshot = null,
            Draft = null,
            RecipeId = null,
            RecipeDeletedAt = recipeDeletedAt,
            RecipeDeletedBy = recipeDeletedBy,
        };
        return Task.FromResult(true);
    }

    public Task<bool> MarkSavedAsync(
        Guid householdId,
        Guid importId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    )
    {
        if (
            !_kept.TryGetValue((householdId, importId), out var import)
            || import.Status != ImportStatus.Drafted
        )
            return Task.FromResult(false);
        _kept[(householdId, importId)] = import with
        {
            Status = ImportStatus.Saved,
            RecipeId = recipeId,
        };
        return Task.FromResult(true);
    }
}
