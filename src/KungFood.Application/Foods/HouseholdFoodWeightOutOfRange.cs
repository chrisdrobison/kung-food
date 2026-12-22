using FluentResults;

namespace KungFood.Application.Foods;

public sealed class HouseholdFoodWeightOutOfRange()
    : Error("the weight is not plausible for that measure");
