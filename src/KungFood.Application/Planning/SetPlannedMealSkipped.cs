using KungFood.Domain.Households;

namespace KungFood.Application.Planning;

/// <summary>
/// Says a planned recipe meal was not cooked (<paramref name="Skipped"/>), or takes that back. <paramref name="Today"/> is the caller's own date:
/// a meal cannot be skipped before its day.
/// </summary>
public sealed record SetPlannedMealSkipped(
    Caller Caller,
    DateOnly Monday,
    Guid MealId,
    bool Skipped,
    DateOnly Today
) : IHouseholdScoped;
