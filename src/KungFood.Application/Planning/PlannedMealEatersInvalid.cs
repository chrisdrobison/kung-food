using FluentResults;
using KungFood.Domain.Planning;

namespace KungFood.Application.Planning;

/// <summary>The eaters are none, name someone who is not in the household, or name someone twice.</summary>
public sealed class PlannedMealEatersInvalid(PlannedMealEatersProblem problem)
    : Error($"the eaters are not valid ({problem})")
{
    public PlannedMealEatersProblem Problem { get; } = problem;
}
