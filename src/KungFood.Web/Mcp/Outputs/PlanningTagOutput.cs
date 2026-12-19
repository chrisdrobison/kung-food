namespace KungFood.Web.Mcp.Outputs;

/// <param name="Recipes">How many recipes have the tag.</param>
internal sealed record PlanningTagOutput(string Name, int Recipes);
