namespace KungFood.Domain.Imports;

/// <summary>A household's attempt to bring a recipe in from a web address, pasted text or an uploaded file.</summary>
/// <param name="SourceUrl">The web address; null for pasted text and files.</param>
/// <param name="Snapshot">What was imported, as it came: the page, the pasted text or the file.</param>
/// <param name="RecipeId">The recipe a member saved from the draft, once saved.</param>
/// <param name="RecipeDeletedAt">When the import's recipe was deleted; the import then keeps no snapshot, draft or recipe id.</param>
/// <param name="RecipeDeletedBy">Who deleted the import's recipe.</param>
/// <param name="Text">The pasted text, read from the snapshot and never stored on the row.</param>
/// <param name="FileName">The name of the uploaded file.</param>
/// <param name="ParentId">For a recipe chosen from a document that holds several, the import of that document.</param>
/// <param name="PartIndex">The recipe's place in that document.</param>
/// <param name="PartTitle">The recipe's title in that document.</param>
/// <param name="Found">The recipes found in a document that waits for a choice; not stored on the row.</param>
/// <param name="Children">The imports already made from the document; not stored on the row.</param>
/// <param name="Image">The copy of the web page's photo, dropped when the import is saved, discarded or its recipe deleted.</param>
/// <param name="Skipped">The entries of a Paprika file that could not be read; not stored on the row.</param>
/// <param name="DriveFileId">The Google Drive file it was read from, copied to the imports chosen from it.</param>
/// <param name="FoundCount">How many recipes a document that waits for a choice was found to hold; null for one recorded before this was kept.</param>
/// <param name="ChosenCount">How many of those recipes have an import that is neither discarded nor its recipe deleted; filled by the queue, not stored on the row.</param>
/// <param name="SourcePictures">How many of the pictures the draft was read from can be shown; filled when one import is read, not stored on the row.</param>
public sealed record Import(
    Guid Id,
    Uri? SourceUrl,
    ImportStatus Status,
    Guid StartedBy,
    DateTimeOffset StartedAt,
    ImportFailure? Failure,
    ImportSnapshot? Snapshot,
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
    string? DriveFileId = null,
    int? FoundCount = null,
    int ChosenCount = 0,
    int SourcePictures = 0
)
{
    /// <summary>What the queue calls the import: the draft's title, else the title found in the document, else the file name, else the address, else "Pasted text".</summary>
    public string DisplayName =>
        new[] { Draft?.Title, PartTitle, FileName }.FirstOrDefault(name =>
            !string.IsNullOrWhiteSpace(name)
        )
        ?? (Snapshot?.FinalUrl ?? SourceUrl)?.AbsoluteUri
        ?? "Pasted text";

    /// <summary>How many found recipes are not chosen yet, never below zero; null when the number found is not known.</summary>
    public int? RecipesLeft => FoundCount is { } found ? Math.Max(0, found - ChosenCount) : null;
}
