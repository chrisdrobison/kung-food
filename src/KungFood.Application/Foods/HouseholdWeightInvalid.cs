using FluentResults;

namespace KungFood.Application.Foods;

public sealed class HouseholdWeightInvalid()
    : Error("the measure, preparation or grams are not valid");
