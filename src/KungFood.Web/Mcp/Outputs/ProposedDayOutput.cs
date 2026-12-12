namespace KungFood.Web.Mcp.Outputs;

/// <param name="Date"><c>yyyy-MM-dd</c>.</param>
/// <param name="Pick">The recipe the app's planner picks for the day; absent when no recipe is left for it.</param>
/// <param name="Alternates">Up to two other recipes the planner would put on the day.</param>
internal sealed record ProposedDayOutput(
    string Date,
    string Weekday,
    ProposedRecipeOutput? Pick,
    IReadOnlyList<ProposedRecipeOutput> Alternates
);
