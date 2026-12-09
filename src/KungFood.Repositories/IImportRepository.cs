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

    /// <summary>Marks a drafted import saved as the given recipe. False, with nothing changed, when the household has no such import or it is not drafted, so one import is saved once.</summary>
    Task<bool> MarkSavedAsync(
        Guid householdId,
        Guid importId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Marks a saved import undone by the account at the time, dropping its snapshot, draft and recipe id. False, with nothing changed, when the household has no such import or it is not saved, so one import is undone once.</summary>
    Task<bool> MarkUndoneAsync(
        Guid householdId,
        Guid importId,
        Guid undoneBy,
        DateTimeOffset undoneAt,
        CancellationToken cancellationToken = default
    );

    /// <summary>Marks an import that is queued, fetched or drafted as failed, keeping its snapshot and dropping any draft. False, with nothing changed, when the household has no such import or it has already failed, been saved or been undone.</summary>
    Task<bool> MarkFailedAsync(
        Guid householdId,
        Guid importId,
        ImportFailure failure,
        CancellationToken cancellationToken = default
    );
}
