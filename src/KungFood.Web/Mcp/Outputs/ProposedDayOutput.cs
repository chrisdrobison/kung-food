namespace KungFood.Web.Mcp.Outputs;

/// <param name="Date"><c>yyyy-MM-dd</c>.</param>
/// <param name="Pick">The recipe the app's planner picks for the day; absent when no recipe is left for it.</param>
/// <param name="Alternates">Up to two other recipes the planner would put on the day.</param>
/// <param name="Eaters">Who the day was proposed for, with the ids commit_week_plan takes in eaterIds.</param>
/// <param name="BudgetMinutes">The time limit the day was proposed for; absent when there was none.</param>
internal sealed record ProposedDayOutput(
    string Date,
    string Weekday,
    ProposedRecipeOutput? Pick,
    IReadOnlyList<ProposedRecipeOutput> Alternates,
    IReadOnlyList<EaterRefOutput> Eaters,
    int? BudgetMinutes
);
