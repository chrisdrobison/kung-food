using FluentResults;
using KungFood.Domain.Planning;

namespace KungFood.Application.Planning;

public sealed class ProposalPicksInvalid(ProposalPicksProblem problem)
    : Error("the picks are not valid")
{
    public ProposalPicksProblem Problem { get; } = problem;
}
