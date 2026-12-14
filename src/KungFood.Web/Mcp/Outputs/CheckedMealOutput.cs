namespace KungFood.Web.Mcp.Outputs;

/// <param name="Entry">The meal's place in the call, from 1.</param>
/// <param name="Day"><c>yyyy-MM-dd</c>.</param>
/// <param name="Faults">Every fault found for the meal; empty when none was found in the lines the catalogue recognises.</param>
internal sealed record CheckedMealOutput(
    int Entry,
    string Day,
    Guid RecipeId,
    string Title,
    IReadOnlyList<PlanFaultOutput> Faults
);
