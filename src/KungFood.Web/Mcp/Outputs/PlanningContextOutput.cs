namespace KungFood.Web.Mcp.Outputs;

/// <param name="MoreCooked">How many cooked recipes were left out of <paramref name="Recipes"/>, the most recent being kept.</param>
/// <param name="MorePantry">How many foods on hand were left out of <paramref name="Pantry"/>.</param>
internal sealed record PlanningContextOutput(
    PlanningWeekOutput Week,
    IReadOnlyList<PlanningEaterOutput> Eaters,
    IReadOnlyList<PlanningRecipeOutput> Recipes,
    int MoreCooked,
    IReadOnlyList<PlanningPantryFoodOutput> Pantry,
    int MorePantry,
    IReadOnlyList<PlanningTagOutput> Tags
);
