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

    public Task<bool> MarkNeedsChoiceAsync(
        Guid householdId,
        Guid importId,
        PageSnapshot snapshot,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<IReadOnlyList<Import>> ListChildrenAsync(
        Guid householdId,
        Guid parentId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<Import>>([
            .. _kept
                .Where(k => k.Key.Household == householdId && k.Value.ParentId == parentId)
                .Select(k => k.Value)
                .OrderBy(i => i.PartIndex),
        ]);

    public Task<IReadOnlyList<Import>> ListOpenAsync(
        Guid householdId,
        int limit,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<Import>>([
            .. _kept
                .Where(k =>
                    k.Key.Household == householdId
                    && k.Value.Status
                        is not (
                            ImportStatus.Saved
                            or ImportStatus.RecipeDeleted
                            or ImportStatus.Discarded
                        )
                )
                .Select(k => k.Value)
                .OrderByDescending(i => i.StartedAt)
                .Take(limit),
        ]);

    public Task<bool> MarkDiscardedAsync(
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken = default
    )
    {
        if (
            !_kept.TryGetValue((householdId, importId), out var import)
            || import.Status
                is not (ImportStatus.NeedsChoice or ImportStatus.Drafted or ImportStatus.Failed)
        )
            return Task.FromResult(false);
        _kept[(householdId, importId)] = import with
        {
            Status = ImportStatus.Discarded,
            Snapshot = null,
            Draft = null,
        };
        return Task.FromResult(true);
    }

    public Task<bool> MarkImageFetchingAsync(
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken = default
    ) =>
        Change(
            householdId,
            importId,
            import => import is { Status: ImportStatus.Drafted, Image: null },
            import => import with { Image = ImportImage.Fetching }
        );

    public Task<bool> MarkImageKeptAsync(
        Guid householdId,
        Guid importId,
        ImportImage image,
        CancellationToken cancellationToken = default
    ) =>
        Change(
            householdId,
            importId,
            import =>
                import is { Status: ImportStatus.Drafted, Image.State: ImportImageState.Fetching },
            import => import with { Image = image }
        );

    public Task<bool> MarkImageFailedAsync(
        Guid householdId,
        Guid importId,
        ImportImageFailure failure,
        CancellationToken cancellationToken = default
    ) =>
        Change(
            householdId,
            importId,
            import =>
                import is { Status: ImportStatus.Drafted, Image.State: ImportImageState.Fetching },
            import => import with { Image = ImportImage.Failed(failure) }
        );

    public Task<ImportImage?> TakeImageAsync(
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken = default
    )
    {
        if (!_kept.TryGetValue((householdId, importId), out var import))
            return Task.FromResult<ImportImage?>(null);
        _kept[(householdId, importId)] = import with { Image = null };
        return Task.FromResult(import.Image);
    }

    private Task<bool> Change(
        Guid householdId,
        Guid importId,
        Func<Import, bool> when,
        Func<Import, Import> change
    )
    {
        if (!_kept.TryGetValue((householdId, importId), out var import) || !when(import))
            return Task.FromResult(false);
        _kept[(householdId, importId)] = change(import);
        return Task.FromResult(true);
    }
}
