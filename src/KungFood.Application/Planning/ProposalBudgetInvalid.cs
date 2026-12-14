using FluentResults;

namespace KungFood.Application.Planning;

/// <summary>A night's time budget is outside the minutes a budget may be.</summary>
public sealed class ProposalBudgetInvalid(int min, int max) : Error("the time budget is not valid")
{
    public int Min { get; } = min;
    public int Max { get; } = max;
}
