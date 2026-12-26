using KungFood.Application.Recipes;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class RecipeTagsReply
{
    public static CallToolResult From(RecipeTagsSet set) =>
        McpReply.Success(
            $"The recipe \"{set.Title}\" (id {set.RecipeId}), version {set.Version}, has the tags: {FormatTags(set.Tags)}. Before: {FormatTags(set.Before)}.",
            new RecipeTagsOutput(set.RecipeId, set.Title, set.Version, set.Tags, set.Before)
        );

    private static string FormatTags(IReadOnlyList<string> tags) =>
        tags.Count == 0 ? "none" : string.Join(", ", tags);
}
