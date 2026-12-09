namespace KungFood.Contracts;

/// <summary>An import of a web page or of pasted text into a household.</summary>
/// <param name="Id">The import's id.</param>
/// <param name="Url">The address the member gave. Null for pasted text.</param>
/// <param name="State">Where the import stands.</param>
/// <param name="StartedBy">The account that started it.</param>
/// <param name="StartedAt">When it was started.</param>
/// <param name="Failure">Why the page was not fetched or read. Present only when the state is failed.</param>
/// <param name="Snapshot">The page that was kept. Present once the page is fetched, also when it then failed to give a draft.</param>
/// <param name="Draft">What was read from the page. Present only when the state is drafted.</param>
/// <param name="Duplicates">Recipes the household already had that the draft looks like, strongest first, at most five. Empty when there are none or the state is not drafted.</param>
/// <param name="RecipeId">The recipe saved from the draft. Present only when the state is saved.</param>
/// <param name="RecipeDeletedAt">When the recipe saved from the import was deleted. Present only when the state is recipe deleted.</param>
/// <param name="Kind">Whether the import is of a web address or of pasted text.</param>
/// <param name="Text">The pasted text, as kept. Present only for a pasted-text import whose state is drafted, for the review screen.</param>
public sealed record ImportDetail(
    Guid Id,
    string? Url,
    ImportState State,
    Guid StartedBy,
    DateTimeOffset StartedAt,
    ImportFailureDetail? Failure,
    ImportSnapshotDetail? Snapshot,
    ImportDraftDetail? Draft,
    IReadOnlyList<ImportDuplicateDetail> Duplicates,
    Guid? RecipeId = null,
    DateTimeOffset? RecipeDeletedAt = null,
    ImportSourceKind Kind = ImportSourceKind.Url,
    string? Text = null
);
