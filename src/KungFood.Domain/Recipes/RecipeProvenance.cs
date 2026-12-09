using KungFood.Domain.Imports;

namespace KungFood.Domain.Recipes;

/// <summary>Where a recipe came from and how it was read: the page's final address (null for pasted text), the method, the import that holds the snapshot, when the page was fetched or the text pasted, the parser rules used, and the model or models whose answers were kept in the draft the member confirmed (null when none).</summary>
public sealed record RecipeProvenance(
    Uri? SourceUrl,
    ExtractedMethod Method,
    Guid ImportId,
    DateTimeOffset ImportedAt,
    int ParserVersion,
    string? AiModel = null
)
{
    public ImportSourceKind Kind =>
        Method == ExtractedMethod.PastedText ? ImportSourceKind.Text : ImportSourceKind.Url;
}
