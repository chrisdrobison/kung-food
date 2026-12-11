using FluentResults;

namespace KungFood.Application.Planning;

public sealed class ProposalWithoutTooLong(int limit) : Error("too many recipes to leave out")
{
    public int Limit { get; } = limit;
}
