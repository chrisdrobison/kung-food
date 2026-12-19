using KungFood.Domain.CookLog;

namespace KungFood.Domain.Planning;

/// <summary>
/// What one eater, named as they are now, last said of a recipe, and <paramref name="Previous"/>, what they said the time before
/// (none when they said it once).
/// </summary>
public sealed record ProposalVerdict(
    Guid RecipeId,
    Guid EaterId,
    string EaterName,
    Verdict Verdict,
    Verdict? Previous = null
)
{
    /// <summary>The eater refused the recipe at both of their last two verdicts.</summary>
    public bool RefusedTwice => this is { Verdict: Verdict.Refused, Previous: Verdict.Refused };
}
