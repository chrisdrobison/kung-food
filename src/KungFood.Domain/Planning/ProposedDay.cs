namespace KungFood.Domain.Planning;

/// <summary>The proposal for one day: a pick with up to two alternates, or leftovers.</summary>
/// <param name="Pick">The recipe proposed; null on a leftovers night and when no recipe is left.</param>
/// <param name="Eaters">Who eats that night.</param>
/// <param name="BudgetMinutes">The time budget, if any.</param>
/// <param name="Locked">Whether the pick was kept from an earlier answer; it then has no alternates.</param>
/// <param name="Scale">How much to cook the pick: 2 when a leftovers night is of it.</param>
/// <param name="Leftovers">What a leftovers night is of.</param>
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
