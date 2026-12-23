using KungFood.Contracts;

namespace KungFood.SampleData.Model;

public sealed record MealData(
    DayOfWeek Day,
    PlannedMealType Kind,
    string? Recipe,
    string? Note,
    DayOfWeek? LeftoversOf,
    CookedData? Cooked
);
