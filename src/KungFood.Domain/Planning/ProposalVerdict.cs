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
);
