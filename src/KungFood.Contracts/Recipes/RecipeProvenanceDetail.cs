using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Where a recipe saved from an import, or written by an assistant, came from and how it was read. Set when the recipe is saved; later edits never change it.</summary>
/// <param name="SourceUrl">The address that answered when the page was fetched, after redirects. Null for pasted text and files.</param>
/// <param name="Method">Which structured data of the page the recipe was read from, or pasted text or an uploaded file.</param>
/// <param name="ImportId">The import it came from; that import holds the page's snapshot. Null for a recipe an assistant wrote.</param>
/// <param name="ImportedAt">When the page was fetched, the text pasted, or the assistant saved the recipe.</param>
/// <param name="ParserVersion">The version of the ingredient line parser's rules that read the lines.</param>
/// <param name="Kind">Whether the recipe came from a web address, from pasted text, from an uploaded file or from an assistant.</param>
/// <param name="AiModel">The model, or the models separated by commas, whose answers filled parts of the draft the member confirmed. Null when no model was used.</param>
/// <param name="FileName">The uploaded file's name. Null unless the recipe came from a file.</param>
/// <param name="AssistantTokenName">For a recipe an assistant wrote: the name of the access token it used, as it was named then. Null otherwise.</param>
/// <param name="DriveFileId">The Google Drive file the recipe was read from. Null unless the recipe came from Drive.</param>
public sealed record RecipeProvenanceDetail(
    string? SourceUrl,
    ImportDraftMethod Method,
    Guid? ImportId,
    DateTimeOffset ImportedAt,
    int ParserVersion,
    string? AiModel = null,
    RecipeSourceKind Kind = RecipeSourceKind.Url,
    string? FileName = null,
    string? AssistantTokenName = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? DriveFileId = null
);
