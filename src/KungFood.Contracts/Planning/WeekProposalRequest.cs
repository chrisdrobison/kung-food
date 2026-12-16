namespace KungFood.Contracts;

/// <summary>What to propose meals for.</summary>
/// <param name="Days">The days to fill, <c>yyyy-MM-dd</c>: at least one, each a different day of the week and not before <c>today</c>.</param>
/// <param name="Today">The caller's own date, <c>yyyy-MM-dd</c>. The server does not know what day it is where the household lives.</param>
/// <param name="Without">Recipes to leave out, at most 100; the ones an earlier answer showed, when asking for others.</param>
/// <param name="Nights">Who eats and the time limit of some of the `days`; a day with no entry is for everyone with no limit.</param>
/// <param name="Locked">Picks to keep, each on one of the `days`, named once, each recipe once. They stay as they are, count for the week, and only the other days are chosen. Nothing is stored.</param>
/// <param name="LeftoversNights">How many of the `days` to give to leftovers of an earlier pick, none by default and at most one fewer than the `days`. Fewer are given when too few days have a pick one to three days before.</param>
/// <param name="Preferences">At most 12 wishes for the week, kept by points that outweigh the others: a recipe is never forced in, so the rules of each night still hold. The answer says which are met.</param>
/// <param name="PantryFirst">How much to prefer recipes whose main foods are in the pantry, `off` by default. A preference, not a rule: it never removes a recipe, breaks a night's rules or outweighs a wish. The pantry, with its use-by dates, is not read when it is `off`.</param>
public sealed record WeekProposalRequest(
    IReadOnlyList<DateOnly> Days,
    DateOnly Today,
    IReadOnlyList<Guid>? Without = null,
    IReadOnlyList<ProposalNightRequest>? Nights = null,
    IReadOnlyList<ProposalLockRequest>? Locked = null,
    int? LeftoversNights = null,
    IReadOnlyList<ProposalPreferenceRequest>? Preferences = null,
    ProposalPantryFirst? PantryFirst = null
);
