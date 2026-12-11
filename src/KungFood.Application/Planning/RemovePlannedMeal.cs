using KungFood.Domain.Households;

namespace KungFood.Application.Planning;

public sealed record RemovePlannedMeal(Caller Caller, DateOnly Monday, Guid MealId)
    : IHouseholdScoped;
