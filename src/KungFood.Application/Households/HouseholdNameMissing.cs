using FluentResults;

namespace KungFood.Application.Households;

public sealed class HouseholdNameMissing() : Error("a household was given an empty name");
