using KungFood.Domain.Imports;

namespace KungFood.Domain.Recipes;

/// <summary>Where a recipe came from and how it was read.</summary>
/// <param name="SourceUrl">The page's final address; null for pasted text and files.</param>
/// <param name="ImportId">The import that holds the snapshot; null for a recipe an assistant wrote.</param>
/// <param name="ImportedAt">When the page was fetched, the text pasted or the assistant saved it.</param>
/// <param name="ParserVersion">The version of the parser rules used.</param>
/// <param name="AiModel">The models whose answers were kept in the draft, or null.</param>
/// <param name="FileName">The name of the uploaded file.</param>
/// <param name="AssistantTokenName">The name the access token had when an assistant wrote the recipe.</param>
/// <param name="AssistantTokenId">That access token, which may no longer exist.</param>
/// <param name="DriveFileId">The Google Drive file it was read from.</param>
public sealed record RecipeProvenance(
    Uri? SourceUrl,
    ExtractionSource Method,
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
            ExtractionSource.PastedText => RecipeSourceKind.Text,
            ExtractionSource.DocumentText
            or ExtractionSource.ImageRead
            or ExtractionSource.PaprikaFile => RecipeSourceKind.File,
            ExtractionSource.AssistantSaved => RecipeSourceKind.Assistant,
            _ => RecipeSourceKind.Url,
        };
}
