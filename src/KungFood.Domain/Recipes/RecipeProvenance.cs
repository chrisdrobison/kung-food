using KungFood.Domain.Imports;

namespace KungFood.Domain.Recipes;

/// <summary>Where a recipe came from and how it was read: the page's final address, the structured data read, the import that holds the snapshot, when the page was fetched and the parser rules used.</summary>
public sealed record RecipeProvenance(
    Uri SourceUrl,
    ExtractedMethod Method,
    Guid ImportId,
    DateTimeOffset ImportedAt,
    int ParserVersion
);
