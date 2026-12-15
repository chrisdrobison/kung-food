using FluentResults;
using KungFood.Domain.Planning;

namespace KungFood.Application.Planning;

/// <summary>Kept picks that break the rules of the night they are kept for, as it is now: each with its faults.</summary>
public sealed class LockedPicksRefused(IReadOnlyList<CheckedMeal> meals)
    : Error("a kept pick breaks the rules of its night")
{
    public IReadOnlyList<CheckedMeal> Meals { get; } = meals;
}
