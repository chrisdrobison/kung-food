using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.CookbookSharing;

/// <summary>What another household may see of a recipe: never its cook log, tags, cookbooks, how it came in or whose copy it is.</summary>
public static class SharedRecipe
{
    public static Recipe HidePrivateParts(Recipe recipe) =>
        recipe with
        {
            Tags = [],
            CookLog = null,
            CopiedFrom = null,
            Provenance = recipe.Provenance is { SourceUrl: not null } provenance
                ? new RecipeProvenance(
                    provenance.SourceUrl,
                    // An assistant's or file's method would say how the recipe came in.
                    provenance.Kind == RecipeSourceKind.Url
                        ? provenance.Method
                        : ExtractionSource.JsonLd,
                    ImportId: null,
                    provenance.ImportedAt,
                    provenance.ParserVersion
                )
                : null,
        };

    public static RecipeListing HideListingPrivateParts(RecipeListing listing) =>
        listing with
        {
            Tags = null,
            LastCookedOn = null,
            Match = null,
            Verdicts = null,
            CookbookIds = null,
        };
}
