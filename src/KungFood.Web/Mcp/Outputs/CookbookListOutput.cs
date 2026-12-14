namespace KungFood.Web.Mcp.Outputs;

/// <param name="Cookbooks">The household's cookbooks by name.</param>
internal sealed record CookbookListOutput(
    int Count,
    IReadOnlyList<CookbookSummaryOutput> Cookbooks
);
