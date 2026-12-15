using FluentResults;
using KungFood.Domain.Planning;

namespace KungFood.Application.Planning;

/// <summary>A preference of a proposal is not valid: <paramref name="Problem"/> says how, from the first one that is wrong.</summary>
public sealed class ProposalPreferenceInvalid(PreferenceProblem problem)
    : Error("a preference of the proposal is not valid")
{
    public PreferenceProblem Problem { get; } = problem;
}
