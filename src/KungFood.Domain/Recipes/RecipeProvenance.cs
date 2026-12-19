using KungFood.Domain.Imports;

namespace KungFood.Domain.Recipes;

/// <summary>
/// Where a recipe came from and how it was read: the page's final address (null for pasted text and files), the method, the import that holds the snapshot
/// (null for a recipe an assistant wrote), when the page was fetched, the text pasted or the assistant saved it, the parser rules used, the model or models whose answers were kept
/// in the draft the member confirmed (null when none), the name of the uploaded file (null unless the recipe came from one), and for a recipe an assistant wrote the name of the
/// access token it used, as it was named then, and that token's id (which may no longer exist), and the Google Drive file the recipe was read from (null unless it came from Drive).
/// </summary>
public sealed record RecipeProvenance(
    Uri? SourceUrl,
    ExtractedMethod Method,
    Guid? ImportId,
    DateTimeOffset ImportedAt,
    int ParserVersion,
    string? AiModel = null,
    string? FileName = null,
    string? AssistantTokenName = null,
    Guid? AssistantTokenId = null,
    string? DriveFileId = null
)
{
    public RecipeSourceKind Kind =>
        Method switch
        {
            ExtractedMethod.PastedText => RecipeSourceKind.Text,
            ExtractedMethod.DocumentText
            or ExtractedMethod.ImageRead
            or ExtractedMethod.PaprikaFile => RecipeSourceKind.File,
            ExtractedMethod.AssistantSaved => RecipeSourceKind.Assistant,
            _ => RecipeSourceKind.Url,
        };
}
