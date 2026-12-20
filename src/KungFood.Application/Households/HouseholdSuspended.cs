using FluentResults;

namespace KungFood.Application.Households;

public sealed class HouseholdSuspended()
    : Error("the household is suspended by the server's admin");
