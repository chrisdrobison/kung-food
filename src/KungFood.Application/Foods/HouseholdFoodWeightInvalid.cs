using FluentResults;

namespace KungFood.Application.Foods;

public sealed class HouseholdFoodWeightInvalid()
    : Error("the measure, preparation or grams are not valid");
