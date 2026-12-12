namespace KungFood.Web.Mcp.Outputs;

/// <param name="Added">True when every entry was added; false when any was refused, and then nothing was added.</param>
/// <param name="Meals">The meals added, in order; empty when nothing was.</param>
/// <param name="Refused">Each entry that could not be added, with why; empty when all were.</param>
/// <param name="Week">The week as it now stands; absent when nothing was added.</param>
internal sealed record WeekPlanCommitOutput(
    bool Added,
    IReadOnlyList<AddedMealOutput> Meals,
    IReadOnlyList<RefusedMealOutput> Refused,
    WeekPlanOutput? Week
);
