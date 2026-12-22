namespace KungFood.Web.Mcp.Outputs;

/// <param name="Count">How many recipes are listed.</param>
/// <param name="Recipes">The recipes, best match first when there was a query, otherwise by title.</param>
internal sealed record RecipeSearchOutput(int Count, IReadOnlyList<RecipeHitOutput> Recipes);
