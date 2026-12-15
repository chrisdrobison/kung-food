namespace KungFood.PlannerModelEvaluation;

public sealed record InventedRecipe(
    Guid Id,
    string Title,
    int? TotalMinutes,
    IReadOnlyList<string> Foods
);
