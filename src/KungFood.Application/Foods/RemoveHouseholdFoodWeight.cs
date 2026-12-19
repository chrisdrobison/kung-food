using KungFood.Domain.Households;

namespace KungFood.Application.Foods;

/// <summary>Takes back the household's weight, so USDA's applies again. Removing one the household has not set is not a failure.</summary>
public sealed record RemoveHouseholdFoodWeight(
    Caller Caller,
    string FoodId,
    string Measure,
    string? Preparation
) : IHouseholdScoped;
