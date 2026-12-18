namespace KungFood.Web.Mcp.Outputs;

/// <param name="Week">The week's Monday, <c>yyyy-MM-dd</c>.</param>
/// <param name="Eaters">The household's eaters now, by name.</param>
/// <param name="EaterRefs">The same eaters with their ids, for commit_week_plan's eaterIds.</param>
/// <param name="Days">Monday to Sunday, each with its meals in order; a day with no meal has an empty list.</param>
internal sealed record WeekPlanOutput(
    string Week,
    IReadOnlyList<string> Eaters,
    IReadOnlyList<EaterRefOutput> EaterRefs,
    IReadOnlyList<PlanDayOutput> Days
);
