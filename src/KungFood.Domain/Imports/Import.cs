namespace KungFood.Domain.Imports;

/// <summary>A household's attempt to bring a recipe in from a web address, from pasted text or from an uploaded file, neither of which has a <paramref name="SourceUrl"/>. For pasted text the snapshot is the text; for a file it is the file itself, named <paramref name="FileName"/>. <paramref name="Text"/> is read from that snapshot for a drafted pasted-text import and is never stored on the row. <paramref name="RecipeId"/> is the recipe a member saved from its draft, once saved. <paramref name="RecipeDeletedAt"/> and <paramref name="RecipeDeletedBy"/> say when and by whom the import's recipe was deleted; an import whose recipe was deleted keeps no snapshot, draft or recipe id. A recipe chosen from a document that holds several is a child import: <paramref name="ParentId"/> is the import of the document, <paramref name="PartIndex"/> the recipe's place in it and <paramref name="PartTitle"/> its title there. <paramref name="Found"/> (the recipes found in a document waiting for a choice) and <paramref name="Skipped"/> (the entries of a Paprika file that could not be read) and <paramref name="Children"/> (the child imports already made from it) are read when the import is read and are never stored on the row. <paramref name="DriveFileId"/> is the Google Drive file a file import was read from, copied to the imports chosen from it. <paramref name="Image"/> is the copy of the page's photo, kept apart from the snapshot, for an import from a web address whose draft names an image; it is dropped when the import is saved, discarded or its recipe deleted.</summary>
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
    string? FileName = null,
    Guid? ParentId = null,
    int? PartIndex = null,
    string? PartTitle = null,
    IReadOnlyList<FoundRecipe>? Found = null,
    IReadOnlyList<Import>? Children = null,
    ImportImage? Image = null,
    IReadOnlyList<SkippedEntry>? Skipped = null,
    string? DriveFileId = null
)
{
    /// <summary>What the queue calls the import: the draft's title, else the title found in the document, else the file name, else the address, else "Pasted text".</summary>
    public string DisplayName =>
        new[] { Draft?.Title, PartTitle, FileName }.FirstOrDefault(name =>
            !string.IsNullOrWhiteSpace(name)
        )
        ?? (Snapshot?.FinalUrl ?? SourceUrl)?.AbsoluteUri
        ?? "Pasted text";
}
