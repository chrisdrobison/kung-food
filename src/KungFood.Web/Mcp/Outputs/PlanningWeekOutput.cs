namespace KungFood.Web.Mcp.Outputs;

/// <param name="Monday">The week's Monday, <c>yyyy-MM-dd</c>.</param>
/// <param name="Sunday">The week's Sunday, <c>yyyy-MM-dd</c>.</param>
/// <param name="Today">The server's UTC date, <c>yyyy-MM-dd</c>.</param>
/// <param name="OpenDays">The days of the week from today on that have no meal, <c>yyyy-MM-dd</c>: the days propose_week_plan fills by default.</param>
internal sealed record PlanningWeekOutput(
    string Monday,
    string Sunday,
    string Today,
    IReadOnlyList<string> OpenDays
);
