using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Planning;

/// <summary>
/// What a proposal is made from. <paramref name="Nights"/> are the days to fill, each with its eaters and budget.
/// <paramref name="Today"/> is the caller's own date. <paramref name="Without"/> are recipes to leave out.
/// <paramref name="FoodsByRecipe"/> are the catalogue foods of each recipe's lines. <paramref name="Verdicts"/> are those of the
/// household's current eaters. <paramref name="PlannedThisWeek"/> are the recipe meals the week holds, which count toward the week's
/// points. <paramref name="Monday"/> is the week's Monday, which seeds the tie-break. <paramref name="Locked"/> are picks kept on
/// some nights, which the solver does not change. <paramref name="LeftoversNights"/> is how many nights to give to leftovers.
/// <paramref name="Preferences"/> are the wishes for the week the solver keeps. <paramref name="PantryFirst"/> is how much to prefer
/// recipes with little to buy; <paramref name="OnHand"/> are the catalogue food ids the pantry has and
/// <paramref name="UnrecognisedByRecipe"/> counts each recipe's lines the catalogue does not know; neither is read when it is off.
/// <paramref name="OutOfStock"/> are the foods the pantry lists with none anywhere, which make a staple to buy.
/// <paramref name="UseBy"/> are the dates of each food on hand; a food is on hand on a night only up to its last day, and one dated
/// from today to the Sunday of the week is to be used up. Neither is read when the pantry is off.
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
    IReadOnlyList<WeekPreference>? Preferences = null,
    PantryFirst PantryFirst = PantryFirst.Off,
    IReadOnlySet<string>? OnHand = null,
    IReadOnlyDictionary<Guid, int>? UnrecognisedByRecipe = null,
    IReadOnlySet<string>? OutOfStock = null,
    IReadOnlyDictionary<string, FoodUseBy>? UseBy = null
);
