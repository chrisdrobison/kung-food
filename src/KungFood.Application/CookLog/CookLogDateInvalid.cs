using FluentResults;
using KungFood.Domain.CookLog;

namespace KungFood.Application.CookLog;

/// <summary>The date cooked is missing, more than a day after the server's date, or before 1900.</summary>
public sealed class CookLogDateInvalid(CookLogDateProblem problem)
    : Error($"the date cooked is not valid ({problem})")
{
    public CookLogDateProblem Problem { get; } = problem;
}
