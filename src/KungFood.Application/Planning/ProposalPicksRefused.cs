using FluentResults;

namespace KungFood.Application.Planning;

/// <summary>One or more picks cannot be added, so none was. Each refusal is also a reason, so a check for its error type still finds it.</summary>
public sealed class ProposalPicksRefused : Error
{
    public ProposalPicksRefused(IReadOnlyList<ProposalPickRefusal> refusals)
        : base("some picks cannot be added")
    {
        Refusals = refusals;
        foreach (var refusal in refusals)
            Reasons.Add(refusal.Error);
    }

    public IReadOnlyList<ProposalPickRefusal> Refusals { get; }
}
