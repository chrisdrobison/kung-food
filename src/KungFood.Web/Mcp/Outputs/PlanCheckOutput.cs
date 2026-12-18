namespace KungFood.Web.Mcp.Outputs;

/// <param name="WouldBeRefused">True when any meal has a blocking fault, so commit_week_plan would refuse the plan.</param>
/// <param name="Meals">Each meal in the order given.</param>
internal sealed record PlanCheckOutput(bool WouldBeRefused, IReadOnlyList<CheckedMealOutput> Meals);
