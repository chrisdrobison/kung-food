using FluentResults;

namespace KungFood.Application.Foods;

public sealed class HouseholdWeightOutOfRange()
    : Error("the weight is not plausible for that measure");
