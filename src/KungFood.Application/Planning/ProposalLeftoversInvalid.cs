using FluentResults;

namespace KungFood.Application.Planning;

/// <summary>The number of leftovers nights asked for is below 0 or leaves no night to cook on: at most one fewer than the days.</summary>
public sealed class ProposalLeftoversInvalid(int max)
    : Error("the number of leftovers nights is not valid")
{
    public int Max { get; } = max;
}
