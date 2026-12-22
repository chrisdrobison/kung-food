using KungFood.Domain.Recipes;

namespace KungFood.Domain.Planning;

/// <summary>What <see cref="PlanCheck"/> needs to know of the recipes named: their titles and times, the verdicts on them and their matched foods.</summary>
public sealed record PlanCheckFacts(
    IReadOnlyList<CandidateRecipe> Recipes,
    IReadOnlyList<ProposalVerdict> Verdicts,
    IReadOnlyDictionary<Guid, IReadOnlyList<LineFood>> FoodsByRecipe
);
