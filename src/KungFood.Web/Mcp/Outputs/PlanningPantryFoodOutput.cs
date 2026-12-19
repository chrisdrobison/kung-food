namespace KungFood.Web.Mcp.Outputs;

/// <param name="FoodId">The catalogue food's id, as preferences take it.</param>
/// <param name="Low">True when no location has it as have.</param>
/// <param name="UseBy">The soonest use-by date from today on across locations, <c>yyyy-MM-dd</c>, or null.</param>
internal sealed record PlanningPantryFoodOutput(
    string FoodId,
    string Name,
    bool Low,
    string? UseBy
);
