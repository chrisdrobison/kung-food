namespace KungFood.Web.Mcp.Outputs;

/// <param name="Recipes">The cookbook's recipes in the cookbook's own order.</param>
internal sealed record CookbookOutput(
    Guid Id,
    string Name,
    string? Description,
    int Count,
    IReadOnlyList<CookbookRecipeOutput> Recipes
);
