using KungFood.Domain.Households;
using KungFood.Domain.Planning;

namespace KungFood.Application.Planning;

/// <summary>Proposes a recipe with alternates for days of a week. Changes nothing.</summary>
/// <param name="Monday">The week's Monday.</param>
/// <param name="Days">The days to fill; null for every day from today on that has no meal.</param>
/// <param name="Today">The caller's own date.</param>
/// <param name="Without">The recipes to leave out.</param>
/// <param name="Nights">Who eats and the time budget on the days named; other days are for every eater, with no budget.</param>
/// <param name="Locked">Picks to keep; one that breaks the rules of its night is refused.</param>
/// <param name="LeftoversNights">How many days to give to leftovers, fewer than the days.</param>
/// <param name="Preferences">Wishes for the week; a tag as typed, a food by its catalogue id.</param>
/// <param name="PantryFirst">How much to prefer recipes with little to buy; off leaves the pantry unread.</param>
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
