namespace KungFood.Web.Mcp.Outputs;

internal sealed record RecipeIngredientGroupOutput(
    string? Name,
    IReadOnlyList<RecipeLineOutput> Lines
);
