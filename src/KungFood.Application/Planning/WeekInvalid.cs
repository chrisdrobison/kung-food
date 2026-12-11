using FluentResults;
using KungFood.Domain.Planning;

namespace KungFood.Application.Planning;

/// <summary>The week is not named by a Monday, or is outside the dates kept.</summary>
public sealed class WeekInvalid(WeekProblem problem) : Error($"the week is not valid ({problem})")
{
    public WeekProblem Problem { get; } = problem;
}
