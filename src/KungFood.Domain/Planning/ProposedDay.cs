namespace KungFood.Domain.Planning;

/// <summary>
/// The proposal for one day: a pick and up to two alternates, none when no recipe is left, with the night it was made for:
/// who eats and the time budget in minutes, if any. A <paramref name="Locked"/> day holds the pick that was kept and has no alternates.
/// A leftovers night has <paramref name="Leftovers"/> and no pick. <paramref name="Scale"/> is how much to cook the pick: 2 when a leftovers night is of it.
/// </summary>
public sealed record ProposedDay(
    DateOnly Day,
    ProposedRecipe? Pick,
    IReadOnlyList<ProposedRecipe> Alternates,
    IReadOnlyList<ProposedEater> Eaters,
    int? BudgetMinutes,
    bool Locked = false,
    int Scale = 1,
    ProposedLeftovers? Leftovers = null
);
