namespace KungFood.Web.Mcp.Outputs;

/// <param name="Week">The week's Monday, <c>yyyy-MM-dd</c>.</param>
/// <param name="Eaters">The household's eaters now, by name.</param>
/// <param name="EaterRefs">The same eaters with their ids, for commit_week_plan's eaterIds.</param>
/// <param name="Days">Monday to Sunday, each with its meals in order; a day with no meal has an empty list.</param>
/// <param name="HouseholdAvoidsFoods">True when some eater has a food they do not eat, so food conflicts are worth reading.</param>
internal sealed record WeekPlanOutput(
    string Week,
    IReadOnlyList<string> Eaters,
    IReadOnlyList<EaterRefOutput> EaterRefs,
    IReadOnlyList<PlanDayOutput> Days,
    bool HouseholdAvoidsFoods
);
