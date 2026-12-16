using KungFood.Domain.Households;
using KungFood.Domain.Planning;

namespace KungFood.Application.Planning;

/// <summary>
/// Proposes a recipe, with alternates, for each of <paramref name="Days"/> of the week that starts on <paramref name="Monday"/>, from
/// <paramref name="Today"/> (the caller's own date) on; when null, for every day of the week from today on that has no meal.
/// Recipes in <paramref name="Without"/> are left out. <paramref name="Nights"/> say who eats and the time budget of the days they
/// name, each a day being proposed for; a day with none is for every eater, with no budget. <paramref name="Locked"/> are picks kept
/// on days being proposed for: they stay, count for the week, and only the other days are chosen; a kept pick that breaks the rules of its night is
/// refused. <paramref name="LeftoversNights"/> days, from none to one fewer than the days, are given to leftovers of an earlier pick.
/// <paramref name="Preferences"/> are wishes for the week the solver keeps; a tag is named as typed and a food by its catalogue id.
/// <paramref name="PantryFirst"/> is how much to prefer recipes with little to buy given the household's pantry; off by default, and then the pantry is not read.
/// Nothing is changed.
/// </summary>
public sealed record ProposeWeek(
    Caller Caller,
    DateOnly Monday,
    IReadOnlyList<DateOnly>? Days,
    DateOnly Today,
    IReadOnlyList<Guid> Without,
    IReadOnlyList<ProposalNightInput>? Nights = null,
    IReadOnlyList<LockedPick>? Locked = null,
    int LeftoversNights = 0,
    IReadOnlyList<WeekPreference>? Preferences = null,
    PantryFirst PantryFirst = PantryFirst.Off
) : IHouseholdScoped;
