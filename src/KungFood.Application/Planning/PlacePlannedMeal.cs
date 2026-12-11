using KungFood.Domain.Households;

namespace KungFood.Application.Planning;

/// <summary>Moves a planned meal to a day of its week and a place in that day, counted without the meal itself.</summary>
public sealed record PlacePlannedMeal(
    Caller Caller,
    DateOnly Monday,
    Guid MealId,
    DateOnly Day,
    int Position
) : IHouseholdScoped;
