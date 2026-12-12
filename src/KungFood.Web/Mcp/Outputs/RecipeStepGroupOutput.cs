namespace KungFood.Web.Mcp.Outputs;

internal sealed record RecipeStepGroupOutput(string? Name, IReadOnlyList<string> Steps);
