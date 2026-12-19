using KungFood.Domain.Households;

namespace KungFood.Application.Foods;

/// <summary>Keeps what one <paramref name="Measure"/> of the food weighs in the household's kitchen. <paramref name="Grams"/> is a decimal with at most one decimal place.</summary>
public sealed record SetHouseholdFoodWeight(
    Caller Caller,
    string FoodId,
    string Measure,
    string? Preparation,
    string Grams
) : IHouseholdScoped;
