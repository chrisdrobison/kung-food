using KungFood.Domain.Imports;

namespace KungFood.Repositories;

/// <summary>Where imports are kept. An import of another household reads as absent.</summary>
public interface IImportRepository
{
    /// <summary>Keeps a new import in the household.</summary>
    Task AddAsync(Guid householdId, Import import, CancellationToken cancellationToken = default);

    /// <summary>The import, or null when the household has none with that id.</summary>
    Task<Import?> FindAsync(
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Marks a queued import fetched with its snapshot. False, with nothing changed, when the household has no such import or it is no longer queued.</summary>
    Task<bool> MarkFetchedAsync(
        Guid householdId,
        Guid importId,
        PageSnapshot snapshot,
        CancellationToken cancellationToken = default
    );

    /// <summary>Keeps the draft of a fetched or drafted import, replacing any earlier one. False, with nothing changed, when the household has no such import or it is queued or failed.</summary>
    Task<bool> MarkDraftedAsync(
        Guid householdId,
        Guid importId,
        ImportDraft draft,
        CancellationToken cancellationToken = default
    );

    /// <summary>Marks an import that is not yet failed as failed, keeping its snapshot and dropping any draft. False, with nothing changed, when the household has no such import or it has already failed.</summary>
    Task<bool> MarkFailedAsync(
        Guid householdId,
        Guid importId,
        ImportFailure failure,
        CancellationToken cancellationToken = default
    );
}
