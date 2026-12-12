namespace KungFood.Web.Mcp.Outputs;

/// <param name="Reason">SameSource when the household has a recipe with the same source address; SimilarContent when it has nearly the same title and foods.</param>
internal sealed record SimilarRecipeOutput(Guid Id, string Title, string Reason);
