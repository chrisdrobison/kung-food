using FluentResults;
using KungFood.Domain.CookLog;

namespace KungFood.Application.CookLog;

/// <summary>A verdict names an eater who is not in the household, or two verdicts name the same eater.</summary>
public sealed class CookLogVerdictInvalid(CookLogVerdictProblem problem, Guid? eaterId = null)
    : Error($"a verdict is not valid ({problem})")
{
    public CookLogVerdictProblem Problem { get; } = problem;

    /// <summary>The eater the verdict names.</summary>
    public Guid? EaterId { get; } = eaterId;
}
