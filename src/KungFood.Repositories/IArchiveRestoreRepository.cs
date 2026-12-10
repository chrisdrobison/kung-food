using KungFood.Domain.Archives;

namespace KungFood.Repositories;

/// <summary>Where archives being brought in are kept. One of another household reads as absent.</summary>
public interface IArchiveRestoreRepository
{
    /// <summary>Keeps a new restore in the household.</summary>
    Task AddAsync(
        Guid householdId,
        ArchiveRestore restore,
        CancellationToken cancellationToken = default
    );

    /// <summary>The restore, or null when the household has none with that id.</summary>
    Task<ArchiveRestore?> FindAsync(
        Guid householdId,
        Guid restoreId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The household's restores, newest first, at most <paramref name="limit"/>.</summary>
    Task<IReadOnlyList<ArchiveRestore>> ListAsync(
        Guid householdId,
        int limit,
        CancellationToken cancellationToken = default
    );

    /// <summary>Marks a queued or running restore running. False, with nothing changed, when the household has no such restore or it has finished.</summary>
    Task<bool> MarkRunningAsync(
        Guid householdId,
        Guid restoreId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Records how many of the archive's recipes have been looked at. False, with nothing changed, when the restore is not running.</summary>
    Task<bool> RecordProgressAsync(
        Guid householdId,
        Guid restoreId,
        int total,
        int done,
        CancellationToken cancellationToken = default
    );

    /// <summary>Marks a running restore done with its summary and clears its kept upload. False, with nothing changed, when it is not running.</summary>
    Task<bool> MarkDoneAsync(
        Guid householdId,
        Guid restoreId,
        ArchiveRestoreSummary summary,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Marks a queued or running restore failed and clears its kept upload. False, with nothing changed, when it has finished.</summary>
    Task<bool> MarkFailedAsync(
        Guid householdId,
        Guid restoreId,
        ArchiveProblem failure,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );
}
