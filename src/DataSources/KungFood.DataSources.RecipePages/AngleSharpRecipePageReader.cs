using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.DataSources.RecipePages;

internal sealed class AngleSharpRecipePageReader : IRecipePageReader
{
    private const int MaxHtmlLength = 16_000_000;

    public ExtractedRecipe? Read(string html, Uri pageUrl)
    {
        if (string.IsNullOrWhiteSpace(html) || html.Length > MaxHtmlLength)
            return null;

        try
        {
            var document = new HtmlParser().ParseDocument(html);
            var canonical = Canonical(document, pageUrl);
            var blocks = document
                .QuerySelectorAll("script")
                .Where(IsJsonLd)
                .Select(script => script.TextContent);

            return JsonLdRecipeReader.Read(blocks, pageUrl, canonical)
                ?? MicrodataRecipeReader.Read(document, pageUrl, canonical);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return null;
        }
    }

    private static bool IsJsonLd(IElement script) =>
        (script.GetAttribute("type") ?? "")
            .Split(';')[0]
            .Trim()
            .Equals("application/ld+json", StringComparison.OrdinalIgnoreCase);

    private static string? Canonical(IDocument document, Uri pageUrl) =>
        document
            .QuerySelectorAll("link[rel][href]")
            .Where(link =>
                link.GetAttribute("rel")!
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Contains("canonical", StringComparer.OrdinalIgnoreCase)
            )
            .Select(link => PageUrls.Absolute(link.GetAttribute("href"), pageUrl))
            .FirstOrDefault(url => url is not null);
}
