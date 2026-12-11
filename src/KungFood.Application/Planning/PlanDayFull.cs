using FluentResults;

namespace KungFood.Application.Planning;

public sealed class PlanDayFull(int limit) : Error("the day already holds the most meals it may")
{
    public int Limit { get; } = limit;
}
