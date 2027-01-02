using FluentResults;

namespace KungFood.Application.Planning;

/// <summary>A meal of the member's own has no title, or one over the limit.</summary>
public sealed class PlannedMealTitleInvalid(int limit) : Error("the title is missing or too long")
{
    public int Limit { get; } = limit;
}
