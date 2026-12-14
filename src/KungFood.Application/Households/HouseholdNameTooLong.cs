using FluentResults;

namespace KungFood.Application.Households;

public sealed class HouseholdNameTooLong(int limit)
    : Error($"a household was given a name longer than {limit} characters")
{
    public int Limit { get; } = limit;
}
