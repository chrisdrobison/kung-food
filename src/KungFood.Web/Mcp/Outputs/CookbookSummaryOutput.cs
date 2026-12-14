namespace KungFood.Web.Mcp.Outputs;

internal sealed record CookbookSummaryOutput(
    Guid Id,
    string Name,
    string? Description,
    int RecipeCount
);
