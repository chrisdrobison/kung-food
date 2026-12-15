namespace KungFood.Contracts;

/// <summary>What is proposed for one day.</summary>
/// <param name="Day">The calendar date, <c>yyyy-MM-dd</c>.</param>
/// <param name="Pick">The recipe proposed for the day; left out when no recipe is left.</param>
/// <param name="Alternates">Up to two more recipes that could take the day; none when no recipe is left.</param>
/// <param name="Eaters">Who the day was proposed for, to pass on when the recipe is added.</param>
/// <param name="BudgetMinutes">The time limit the day was proposed for; left out when there was none.</param>
/// <param name="Locked">True when the pick is one that was kept; it has no alternates.</param>
/// <param name="Scale">How much to cook the pick: 2 when a leftovers night is of it, else 1. Pass it as `scale` when the pick is added.</param>
/// <param name="Leftovers">Set when the day is a leftovers night: it has no pick and is of the meal named.</param>
public sealed record ProposedDayDetail(
    DateOnly Day,
    ProposedRecipeDetail? Pick,
    IReadOnlyList<ProposedRecipeDetail> Alternates,
    IReadOnlyList<PlannedEaterDetail> Eaters,
    int? BudgetMinutes,
    bool Locked,
    int Scale,
    ProposedLeftoversDetail? Leftovers
);
