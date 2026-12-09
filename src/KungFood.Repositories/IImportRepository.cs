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

    /// <summary>The saved import whose recipe is the given one, or null when the household has none. A saved import's recipe may already be gone from a half-done delete.</summary>
    Task<Import?> FindByRecipeAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Marks a saved import as having had its recipe deleted by the account at the time, dropping its snapshot, draft and recipe id. False, with nothing changed, when the household has no such import or it is not saved, so one import is marked once.</summary>
    Task<bool> MarkRecipeDeletedAsync(
        Guid householdId,
        Guid importId,
        Guid recipeDeletedBy,
        DateTimeOffset recipeDeletedAt,
        CancellationToken cancellationToken = default
    );

    /// <summary>Marks an import that is queued, fetched or drafted as failed, keeping its snapshot and dropping any draft. False, with nothing changed, when the household has no such import or it has already failed, been saved, had its recipe deleted or been discarded.</summary>
    Task<bool> MarkFailedAsync(
        Guid householdId,
        Guid importId,
        ImportFailure failure,
        CancellationToken cancellationToken = default
    );

    /// <summary>Marks a queued import as waiting for a choice among the recipes found in its text, keeping its snapshot. False, with nothing changed, when the household has no such import or it is no longer queued.</summary>
    Task<bool> MarkNeedsChoiceAsync(
        Guid householdId,
        Guid importId,
        PageSnapshot snapshot,
        CancellationToken cancellationToken = default
    );

    /// <summary>The imports made from the recipes chosen out of one import, oldest first, whatever their state.</summary>
    Task<IReadOnlyList<Import>> ListChildrenAsync(
        Guid householdId,
        Guid parentId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The household's imports that are not finished (queued, fetched, waiting for a choice, drafted or failed), newest first, at most <paramref name="limit"/>.</summary>
    Task<IReadOnlyList<Import>> ListOpenAsync(
        Guid householdId,
        int limit,
        CancellationToken cancellationToken = default
    );

    /// <summary>Marks an import that is waiting for a choice, drafted or failed as discarded, dropping its snapshot and draft. False, with nothing changed, when the household has no such import or it is in another state.</summary>
    Task<bool> MarkDiscardedAsync(
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken = default
    );
}
