using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>An import of a web page, of pasted text or of an uploaded file into a household.</summary>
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
/// <param name="Kind">Whether the import is of a web address, of pasted text or of an uploaded file.</param>
/// <param name="Text">The pasted text, or the text taken out of the uploaded file. Present only for a pasted-text or file import whose state is drafted, for the review screen.</param>
/// <param name="FileName">The uploaded file's name as kept: no folders, at most 200 characters. Null unless the import is of a file.</param>
/// <param name="ParentId">The import of the document this recipe was chosen from. Absent unless the import is a chosen recipe.</param>
/// <param name="PartIndex">The recipe's place in the document it was chosen from. Absent unless the import is a chosen recipe.</param>
/// <param name="Found">The recipes found in the document, in order. Present only when the state is needs-choice.</param>
/// <param name="Children">The imports made from the recipes already chosen, by place in the document, leaving out any that were discarded or whose recipe was deleted. Present only when the state is needs-choice.</param>
/// <param name="Image">The copy of the photo. Present only for an import from a web address whose draft names an image, or from a Paprika recipe with a photo, while it is being fetched, kept or failed; absent once the import is saved or discarded.</param>
/// <param name="Skipped">The entries of a Paprika file that could not be read, with the reason for each. Present only when the state is needs-choice and the import is of a Paprika file.</param>
/// <param name="DriveFileId">The Google Drive file the import was read from. Absent unless the import came from Drive.</param>
/// <param name="SourcePictures">How many pictures the draft was read from can be shown, each at its source picture address: 1 for a photo, more for a Word file of pictures, 0 for everything else.</param>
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
    string? Text = null,
    string? FileName = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? ParentId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? PartIndex = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        IReadOnlyList<FoundRecipeDetail>? Found = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        IReadOnlyList<ImportListItem>? Children = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        ImportImageDetail? Image = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        IReadOnlyList<SkippedEntryDetail>? Skipped = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? DriveFileId = null,
    int SourcePictures = 0
);
