using KungFood.Domain.Recipes;

namespace KungFood.Domain.Planning;

/// <summary>
/// What a proposal is made from. <paramref name="Nights"/> are the days to fill, each with its eaters and budget.
/// <paramref name="Today"/> is the caller's own date. <paramref name="Without"/> are recipes to leave out.
/// <paramref name="FoodsByRecipe"/> are the catalogue foods of each recipe's lines. <paramref name="Verdicts"/> are those of the
/// household's current eaters. <paramref name="PlannedThisWeek"/> are the recipe meals the week holds, which count toward the week's
/// points. <paramref name="Monday"/> is the week's Monday, which seeds the tie-break. <paramref name="Locked"/> are picks kept on
/// some nights, which the solver does not change. <paramref name="LeftoversNights"/> is how many nights to give to leftovers.
/// <paramref name="Preferences"/> are the wishes for the week the solver keeps.
/// </summary>
public sealed record WeekProposalFacts(
    IReadOnlyList<ProposalRecipe> Recipes,
    IReadOnlyList<ProposalVerdict> Verdicts,
    IReadOnlyDictionary<Guid, DateOnly> LastCooked,
    IReadOnlyList<PlannedRecipe> PlannedThisWeek,
    IReadOnlySet<Guid> PlannedLastWeek,
    IReadOnlyList<ProposalNight> Nights,
    DateOnly Today,
    IReadOnlySet<Guid> Without,
    IReadOnlyDictionary<Guid, IReadOnlyList<LineFood>> FoodsByRecipe,
    DateOnly Monday,
    IReadOnlyList<LockedPick>? Locked = null,
    int LeftoversNights = 0,
    IReadOnlyList<WeekPreference>? Preferences = null
);
