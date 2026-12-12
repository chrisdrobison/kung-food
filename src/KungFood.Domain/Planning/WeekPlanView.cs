using KungFood.Domain.Eaters;

namespace KungFood.Domain.Planning;

/// <summary>A week plan as it is read, with the household's eaters at the time. <paramref name="HouseholdAvoidsFoods"/> is whether any of them keeps a food.</summary>
public sealed record WeekPlanView(
    DateOnly Monday,
    IReadOnlyList<Eater> Eaters,
    IReadOnlyList<PlannedMealView> Meals,
    DateTimeOffset? AddedToShoppingAt,
    bool HouseholdAvoidsFoods
);
