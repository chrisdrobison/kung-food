using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Planning;

/// <summary>What a week proposal is made from. The pantry facts are not read when <paramref name="PantryFirst"/> is off.</summary>
/// <param name="PlannedThisWeek">The recipe meals the week already holds, which count toward its points.</param>
/// <param name="Nights">The days to fill, each with its eaters and budget.</param>
/// <param name="Today">The caller's own date.</param>
/// <param name="Without">The recipes to leave out.</param>
/// <param name="FoodsByRecipe">The catalogue foods of each recipe's lines.</param>
/// <param name="Monday">The week's Monday, which seeds the tie-break.</param>
/// <param name="Locked">The picks kept on some nights, which the solver does not change.</param>
/// <param name="LeftoversNights">How many nights to give to leftovers.</param>
/// <param name="Preferences">The wishes for the week.</param>
/// <param name="PantryFirst">How much to prefer recipes with little to buy.</param>
/// <param name="OnHand">The catalogue food ids the pantry has.</param>
/// <param name="UnrecognisedByRecipe">How many of each recipe's lines the catalogue does not know.</param>
/// <param name="OutOfStock">The foods the pantry lists with none anywhere, which make a staple to buy.</param>
/// <param name="UseBy">The dates of the foods on hand; a food is on hand only up to its last day.</param>
/// <param name="FoodsToAvoidByRecipe">
/// The foods, linked recipes' included, that decide what a recipe may not be proposed for; null means <paramref name="FoodsByRecipe"/>.
/// </param>
public sealed record WeekProposalFacts(
    IReadOnlyList<CandidateRecipe> Recipes,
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
    IReadOnlyDictionary<string, FoodUseBy>? UseBy = null,
    IReadOnlyDictionary<Guid, IReadOnlyList<LineFood>>? FoodsToAvoidByRecipe = null
);
