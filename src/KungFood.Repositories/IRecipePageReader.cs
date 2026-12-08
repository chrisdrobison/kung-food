using KungFood.Domain.Imports;

namespace KungFood.Repositories;

/// <summary>
/// Reads the recipe a page publishes in its schema.org JSON-LD, else its microdata. It works on the HTML it is handed and
/// does no I/O, so it never knows a household. It returns null when the page has no recipe, and never throws for any text.
/// </summary>
public interface IRecipePageReader
{
    /// <param name="html">The page's HTML.</param>
    /// <param name="pageUrl">Where the page came from; relative image and link addresses are resolved against it.</param>
    ExtractedRecipe? Read(string html, Uri pageUrl);
}
