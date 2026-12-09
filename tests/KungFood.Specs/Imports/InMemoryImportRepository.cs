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

    private Task<bool> Close(
        Guid householdId,
        Guid importId,
        Func<Import, Import> close,
        params ImportStatus[] from
    )
    {
        lock (_gate)
        {
            var at = _kept.FindIndex(k => k.HouseholdId == householdId && k.Import.Id == importId);
            if (at < 0 || !from.Contains(_kept[at].Import.Status))
                return Task.FromResult(false);
            _kept[at] = (householdId, close(_kept[at].Import));
            return Task.FromResult(true);
        }
    }
}
