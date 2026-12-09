using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.Specs.Imports;

public sealed class InMemoryImportRepository : IImportRepository
{
    private readonly object _gate = new();
    private readonly List<(Guid HouseholdId, Import Import)> _kept = [];

    public int Count
    {
        get
        {
            lock (_gate)
                return _kept.Count;
        }
    }

    public Task AddAsync(
        Guid householdId,
        Import import,
        CancellationToken cancellationToken = default
    )
    {
        lock (_gate)
            _kept.Add((householdId, import));
        return Task.CompletedTask;
    }

    public Task<Import?> FindAsync(
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken = default
    )
    {
        lock (_gate)
            return Task.FromResult(
                _kept
                    .Where(k => k.HouseholdId == householdId && k.Import.Id == importId)
                    .Select(k => k.Import)
                    .FirstOrDefault()
            );
    }

    public Task<Import?> FindByRecipeAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    )
    {
        lock (_gate)
            return Task.FromResult(
                _kept
                    .Where(k =>
                        k.HouseholdId == householdId
                        && k.Import is { Status: ImportStatus.Saved } saved
                        && saved.RecipeId == recipeId
                    )
                    .Select(k => k.Import)
                    .FirstOrDefault()
            );
    }

    public Task<bool> MarkFetchedAsync(
        Guid householdId,
        Guid importId,
        PageSnapshot snapshot,
        CancellationToken cancellationToken = default
    ) =>
        Close(
            householdId,
            importId,
            import => import with { Status = ImportStatus.Fetched, Snapshot = snapshot },
            ImportStatus.Queued
        );

    public Task<bool> MarkDraftedAsync(
        Guid householdId,
        Guid importId,
        ImportDraft draft,
        CancellationToken cancellationToken = default
    ) =>
        Close(
            householdId,
            importId,
            import => import with { Status = ImportStatus.Drafted, Failure = null, Draft = draft },
            ImportStatus.Fetched,
            ImportStatus.Drafted
        );

    public Task<bool> MarkFailedAsync(
        Guid householdId,
        Guid importId,
        ImportFailure failure,
        CancellationToken cancellationToken = default
    ) =>
        Close(
            householdId,
            importId,
            import => import with { Status = ImportStatus.Failed, Failure = failure, Draft = null },
            ImportStatus.Queued,
            ImportStatus.Fetched,
            ImportStatus.NeedsChoice,
            ImportStatus.Drafted
        );

    public Task<bool> MarkSavedAsync(
        Guid householdId,
        Guid importId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        Close(
            householdId,
            importId,
            import => import with { Status = ImportStatus.Saved, RecipeId = recipeId },
            ImportStatus.Drafted
        );

    public Task<bool> MarkRecipeDeletedAsync(
        Guid householdId,
        Guid importId,
        Guid recipeDeletedBy,
        DateTimeOffset recipeDeletedAt,
        CancellationToken cancellationToken = default
    ) =>
        Close(
            householdId,
            importId,
            import =>
                import with
                {
                    Status = ImportStatus.RecipeDeleted,
                    Snapshot = null,
                    Draft = null,
                    RecipeId = null,
                    RecipeDeletedAt = recipeDeletedAt,
                    RecipeDeletedBy = recipeDeletedBy,
                },
            ImportStatus.Saved
        );

    public Task<bool> MarkNeedsChoiceAsync(
        Guid householdId,
        Guid importId,
        PageSnapshot snapshot,
        CancellationToken cancellationToken = default
    ) =>
        Close(
            householdId,
            importId,
            import => import with { Status = ImportStatus.NeedsChoice, Snapshot = snapshot },
            ImportStatus.Queued
        );

    public Task<IReadOnlyList<Import>> ListChildrenAsync(
        Guid householdId,
        Guid parentId,
        CancellationToken cancellationToken = default
    )
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<Import>>([
                .. _kept
                    .Where(k => k.HouseholdId == householdId && k.Import.ParentId == parentId)
                    .Select(k => k.Import)
                    .OrderBy(i => i.PartIndex),
            ]);
    }

    public Task<IReadOnlyList<Import>> ListOpenAsync(
        Guid householdId,
        int limit,
        CancellationToken cancellationToken = default
    )
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<Import>>([
                .. _kept
                    .Where(k =>
                        k.HouseholdId == householdId
                        && k.Import.Status
                            is not (
                                ImportStatus.Saved
                                or ImportStatus.RecipeDeleted
                                or ImportStatus.Discarded
                            )
                    )
                    .Select(k => k.Import)
                    .OrderByDescending(i => i.StartedAt)
                    .ThenByDescending(i => i.Id)
                    .Take(limit),
            ]);
    }

    public Task<bool> MarkDiscardedAsync(
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken = default
    ) =>
        Close(
            householdId,
            importId,
            import =>
                import with
                {
                    Status = ImportStatus.Discarded,
                    Snapshot = null,
                    Draft = null,
                },
            ImportStatus.NeedsChoice,
            ImportStatus.Drafted,
            ImportStatus.Failed
        );

    public Task<bool> MarkImageFetchingAsync(
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken = default
    ) =>
        Close(
            householdId,
            importId,
            import => import with { Image = ImportImage.Fetching },
            import => import.Image is null,
            ImportStatus.Drafted
        );

    public Task<bool> MarkImageKeptAsync(
        Guid householdId,
        Guid importId,
        ImportImage image,
        CancellationToken cancellationToken = default
    ) =>
        Close(
            householdId,
            importId,
            import => import with { Image = image },
            import => import.Image is { State: ImportImageState.Fetching },
            ImportStatus.Drafted
        );

    public Task<bool> MarkImageFailedAsync(
        Guid householdId,
        Guid importId,
        ImportImageFailure failure,
        CancellationToken cancellationToken = default
    ) =>
        Close(
            householdId,
            importId,
            import => import with { Image = ImportImage.Failed(failure) },
            import => import.Image is { State: ImportImageState.Fetching },
            ImportStatus.Drafted
        );

    public Task<ImportImage?> TakeImageAsync(
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken = default
    )
    {
        lock (_gate)
        {
            var at = _kept.FindIndex(k => k.HouseholdId == householdId && k.Import.Id == importId);
            if (at < 0)
                return Task.FromResult<ImportImage?>(null);

            var image = _kept[at].Import.Image;
            _kept[at] = (householdId, _kept[at].Import with { Image = null });
            return Task.FromResult(image);
        }
    }

    private Task<bool> Close(
        Guid householdId,
        Guid importId,
        Func<Import, Import> close,
        Func<Import, bool> when,
        params ImportStatus[] from
    ) => Close(householdId, importId, close, from, when);

    private Task<bool> Close(
        Guid householdId,
        Guid importId,
        Func<Import, Import> close,
        params ImportStatus[] from
    ) => Close(householdId, importId, close, from, null);

    private Task<bool> Close(
        Guid householdId,
        Guid importId,
        Func<Import, Import> close,
        ImportStatus[] from,
        Func<Import, bool>? when
    )
    {
        lock (_gate)
        {
            var at = _kept.FindIndex(k => k.HouseholdId == householdId && k.Import.Id == importId);
            if (
                at < 0
                || !from.Contains(_kept[at].Import.Status)
                || when?.Invoke(_kept[at].Import) == false
            )
                return Task.FromResult(false);
            _kept[at] = (householdId, close(_kept[at].Import));
            return Task.FromResult(true);
        }
    }
}
