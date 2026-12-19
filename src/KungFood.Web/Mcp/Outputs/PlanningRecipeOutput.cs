namespace KungFood.Web.Mcp.Outputs;

/// <param name="LastCookedOn"><c>yyyy-MM-dd</c>.</param>
/// <param name="Verdicts">Each eater's newest verdict on the recipe; an eater who gave none is not listed.</param>
/// <param name="RefusedTwiceBy">Ids of the eaters who refused it at both of their last two verdicts: it is never proposed on a night they eat.</param>
internal sealed record PlanningRecipeOutput(
    Guid Id,
    string Title,
    string LastCookedOn,
    IReadOnlyList<PlanningVerdictOutput> Verdicts,
    IReadOnlyList<Guid> RefusedTwiceBy
);
