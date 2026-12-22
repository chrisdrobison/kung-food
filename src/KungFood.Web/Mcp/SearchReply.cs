using System.Text;
using KungFood.Domain.Recipes;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class SearchReply
{
    public static CallToolResult From(string? query, IReadOnlyList<RecipeListing> listings)
    {
        var hits = listings.Select(ToHit).ToList();
        var text = new StringBuilder();
        text.AppendLine(
            hits.Count == 0
                ? "No recipes found."
                : $"{hits.Count} {(hits.Count == 1 ? "recipe" : "recipes")}{(string.IsNullOrWhiteSpace(query) ? "" : $" for \"{query.Trim()}\"")}:"
        );
        foreach (var (hit, number) in hits.Select((h, i) => (h, i + 1)))
        {
            text.Append($"{number}. {hit.Title} (id {hit.Id})");
            if (hit.Tags.Count > 0)
                text.Append($"; tags: {string.Join(", ", hit.Tags)}");
            if (hit.MatchedIn is not null)
                text.Append($"; matched in {hit.MatchedIn}: {hit.MatchedText}");
            if (hit.LastCookedOn is not null)
                text.Append($"; last cooked {hit.LastCookedOn}");
            text.AppendLine();
        }
        if (hits.Count > 0)
            text.AppendLine("Use get_recipe with an id to read one recipe in full.");

        return McpReply.Success(
            text.ToString().TrimEnd(),
            new RecipeSearchOutput(hits.Count, hits)
        );
    }

    private static RecipeHitOutput ToHit(RecipeListing listing) =>
        new(
            listing.Id,
            listing.Title,
            listing.Tags ?? [],
            listing.Match is { Kind: not RecipeMatchKind.Title } match
                ? match.Kind.ToString().ToLowerInvariant()
                : null,
            listing.Match is { Kind: not RecipeMatchKind.Title } found ? found.Text : null,
            listing.LastCookedOn?.ToString("yyyy-MM-dd")
        );
}
