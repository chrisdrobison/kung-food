namespace KungFood.Contracts;

/// <summary>A household's plan for one week.</summary>
/// <param name="Week">The week's Monday, <c>yyyy-MM-dd</c>.</param>
/// <param name="Eaters">The household's eaters now: members first, then eaters with no login.</param>
/// <param name="Meals">The week's meals by day, then position. Empty for a week nobody planned.</param>
/// <param name="AddedToShoppingAt">When the week was last put on the shopping list, or none.</param>
/// <param name="HouseholdAvoidsFoods">Whether any eater of the household now has a food they do not eat, so the page can say what its warnings cannot promise.</param>
public sealed record WeekPlanDetail(
    DateOnly Week,
    IReadOnlyList<PlannedEaterDetail> Eaters,
    IReadOnlyList<PlannedMealDetail> Meals,
    DateTimeOffset? AddedToShoppingAt,
    bool HouseholdAvoidsFoods
);
