using KungFood.Domain.CookLog;

namespace KungFood.Domain.Planning;

/// <summary>What one eater, named as they are now, last said of a recipe.</summary>
public sealed record ProposalVerdict(Guid RecipeId, string EaterName, Verdict Verdict);
