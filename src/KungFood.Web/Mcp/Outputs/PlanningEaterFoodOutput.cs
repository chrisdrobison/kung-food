namespace KungFood.Web.Mcp.Outputs;

/// <param name="FoodId">The catalogue food's id, as preferences take it.</param>
/// <param name="Kind">allergy or avoids.</param>
internal sealed record PlanningEaterFoodOutput(string FoodId, string Name, string Kind);
