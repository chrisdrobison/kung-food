namespace KungFood.Web.Mcp.Outputs;

/// <param name="Entry">The entry's place in the call, from 1.</param>
/// <param name="Day"><c>yyyy-MM-dd</c>.</param>
internal sealed record AddedMealOutput(int Entry, string Day, Guid RecipeId, string Title);
