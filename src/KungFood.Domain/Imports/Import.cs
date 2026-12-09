namespace KungFood.Domain.Imports;

/// <summary>A household's attempt to bring a recipe in from a web address, from pasted text or from an uploaded file, neither of which has a <paramref name="SourceUrl"/>. For pasted text the snapshot is the text; for a file it is the file itself, named <paramref name="FileName"/>. <paramref name="Text"/> is read from that snapshot for a drafted pasted-text import and is never stored on the row. <paramref name="RecipeId"/> is the recipe a member saved from its draft, once saved. <paramref name="RecipeDeletedAt"/> and <paramref name="RecipeDeletedBy"/> say when and by whom the import's recipe was deleted; an import whose recipe was deleted keeps no snapshot, draft or recipe id.</summary>
public sealed record Import(
    Guid Id,
    Uri? SourceUrl,
    ImportStatus Status,
    Guid StartedBy,
    DateTimeOffset StartedAt,
    ImportFailure? Failure,
    PageSnapshot? Snapshot,
    ImportDraft? Draft = null,
    Guid? RecipeId = null,
    DateTimeOffset? RecipeDeletedAt = null,
    Guid? RecipeDeletedBy = null,
    ImportSourceKind Kind = ImportSourceKind.Url,
    string? Text = null,
    string? FileName = null
);
