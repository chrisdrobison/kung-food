using KungFood.Domain.Eaters;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Planning;

/// <summary>
/// What a proposal is made from. <paramref name="Days"/> are the days to fill. <paramref name="Today"/> is the caller's own date.
/// <paramref name="Without"/> are recipes to leave out. <paramref name="FoodsByRecipe"/> are the catalogue foods of each recipe's lines
/// and <paramref name="Eaters"/> are who eats in the household now: a recipe with a food one of them does not eat is never proposed.
/// </summary>
public sealed record WeekProposalFacts(
    IReadOnlyList<ProposalRecipe> Recipes,
    IReadOnlyList<ProposalVerdict> Verdicts,
    IReadOnlyDictionary<Guid, DateOnly> LastCooked,
    IReadOnlySet<Guid> PlannedThisWeek,
    IReadOnlySet<Guid> PlannedLastWeek,
    IReadOnlyList<DateOnly> Days,
    DateOnly Today,
    IReadOnlySet<Guid> Without,
    IReadOnlyDictionary<Guid, IReadOnlyList<LineFood>> FoodsByRecipe,
    IReadOnlyList<Eater> Eaters
);
