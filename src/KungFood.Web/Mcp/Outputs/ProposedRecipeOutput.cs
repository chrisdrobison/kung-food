namespace KungFood.Web.Mcp.Outputs;

/// <param name="Id">The recipe's id, which commit_week_plan takes as recipeId.</param>
/// <param name="Reasons">Short phrases for the facts that put it here, such as "Sam loved it" or "not cooked for 3 weeks".</param>
internal sealed record ProposedRecipeOutput(Guid Id, string Title, IReadOnlyList<string> Reasons);
