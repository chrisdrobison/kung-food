using KungFood.Domain.Archives;
using KungFood.Repositories;

namespace KungFood.Testing;

/// <summary>Archives being brought in, held in memory. A restore of another household reads as absent.</summary>
public sealed class InMemoryArchiveRestoreRepository : IArchiveRestoreRepository
{
    private readonly object _lock = new();
    private readonly Dictionary<(Guid Household, Guid Restore), ArchiveRestore> _kept = [];

    public Task AddAsync(
        Guid householdId,
        ArchiveRestore restore,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
            _kept[(householdId, restore.Id)] = restore;
        return Task.CompletedTask;
    }

    public Task<ArchiveRestore?> FindAsync(
        Guid householdId,
        Guid restoreId,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
            return Task.FromResult(_kept.GetValueOrDefault((householdId, restoreId)));
    }

    public Task<IReadOnlyList<ArchiveRestore>> ListAsync(
        Guid householdId,
        int limit,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
            return Task.FromResult<IReadOnlyList<ArchiveRestore>>([
                .. _kept
                    .Where(k => k.Key.Household == householdId)
                    .Select(k => k.Value)
                    .OrderByDescending(r => r.StartedAt)
                    .ThenByDescending(r => r.Id)
                    .Take(limit),
            ]);
    }

    public Task<bool> MarkRunningAsync(
        Guid householdId,
        Guid restoreId,
        CancellationToken cancellationToken = default
    ) =>
        Change(
            householdId,
            restoreId,
            r => r.Status is ArchiveRestoreStatus.Queued or ArchiveRestoreStatus.Running,
            r => r with { Status = ArchiveRestoreStatus.Running }
        );

    public Task<bool> RecordProgressAsync(
        Guid householdId,
        Guid restoreId,
        int total,
        int done,
        CancellationToken cancellationToken = default
    ) =>
        Change(
            householdId,
            restoreId,
            r => r.Status == ArchiveRestoreStatus.Running,
            r => r with { RecipesTotal = total, RecipesDone = done }
        );

    public Task<bool> MarkDoneAsync(
        Guid householdId,
        Guid restoreId,
        ArchiveRestoreSummary summary,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        Change(
            householdId,
            restoreId,
            r => r.Status == ArchiveRestoreStatus.Running,
            r =>
                r with
                {
                    Status = ArchiveRestoreStatus.Done,
                    Blob = null,
                    FinishedAt = at,
                    Summary = summary,
                }
        );

    public Task<bool> MarkFailedAsync(
        Guid householdId,
        Guid restoreId,
        ArchiveProblem failure,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        Change(
            householdId,
            restoreId,
            r => r.Status is ArchiveRestoreStatus.Queued or ArchiveRestoreStatus.Running,
            r =>
                r with
                {
                    Status = ArchiveRestoreStatus.Failed,
                    Blob = null,
                    FinishedAt = at,
                    Failure = failure,
                }
        );

    private Task<bool> Change(
        Guid householdId,
        Guid restoreId,
        Func<ArchiveRestore, bool> allowed,
        Func<ArchiveRestore, ArchiveRestore> change
    )
    {
        lock (_lock)
        {
            if (!_kept.TryGetValue((householdId, restoreId), out var restore) || !allowed(restore))
                return Task.FromResult(false);
            _kept[(householdId, restoreId)] = change(restore);
            return Task.FromResult(true);
        }
    }
}
