namespace KungFood.Web.Mcp.Outputs;

/// <param name="Date"><c>yyyy-MM-dd</c>.</param>
internal sealed record PlanDayOutput(
    string Date,
    string Weekday,
    IReadOnlyList<PlanMealOutput> Meals
);
