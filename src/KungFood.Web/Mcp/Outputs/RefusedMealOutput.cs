namespace KungFood.Web.Mcp.Outputs;

/// <param name="Entry">The entry's place in the call, from 1.</param>
/// <param name="Day">The day as sent.</param>
/// <param name="RecipeId">The recipe id as sent.</param>
internal sealed record RefusedMealOutput(int Entry, string? Day, string? RecipeId, string Reason);
