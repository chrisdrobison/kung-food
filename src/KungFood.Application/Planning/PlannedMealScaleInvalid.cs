using FluentResults;

namespace KungFood.Application.Planning;

/// <summary>The scale is not an exact fraction above 0 with each part at most the limit, or only one part was given.</summary>
public sealed class PlannedMealScaleInvalid(int limit) : Error("the scale is not valid")
{
    public int Limit { get; } = limit;
}
