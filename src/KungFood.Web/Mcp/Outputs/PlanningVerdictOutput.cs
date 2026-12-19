namespace KungFood.Web.Mcp.Outputs;

/// <param name="Verdict">loved, liked, tolerated or refused.</param>
/// <param name="CookedOn">The day the recipe was cooked, <c>yyyy-MM-dd</c>.</param>
internal sealed record PlanningVerdictOutput(Guid EaterId, string Verdict, string CookedOn);
