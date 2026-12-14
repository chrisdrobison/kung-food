namespace KungFood.Domain.Planning;

/// <summary>
/// One fault of a recipe on a night. An allergy or avoided food names the eater and the food; over time names the recipe's
/// <paramref name="Minutes"/> and the night's <paramref name="BudgetMinutes"/>; a refusal twice names the eater.
/// </summary>
public sealed record NightFault(
    NightFaultKind Kind,
    Guid? EaterId = null,
    string? EaterName = null,
    string? FoodName = null,
    int? Minutes = null,
    int? BudgetMinutes = null
);
