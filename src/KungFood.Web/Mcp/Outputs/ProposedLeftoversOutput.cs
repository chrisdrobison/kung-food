namespace KungFood.Web.Mcp.Outputs;

/// <param name="SourceDate">The day the meal is cooked, <c>yyyy-MM-dd</c>, one to three days before the leftovers night.</param>
/// <param name="Id">The recipe the leftovers are of; pass it as recipeId with leftovers true to commit_week_plan.</param>
internal sealed record ProposedLeftoversOutput(string SourceDate, Guid Id, string Title);
