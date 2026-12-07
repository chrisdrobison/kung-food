using FluentResults;

namespace KungFood.Application.Eaters;

public sealed class EaterNameTooLong(int limit)
    : Error($"an eater was given a name longer than {limit} characters")
{
    public int Limit { get; } = limit;
}
