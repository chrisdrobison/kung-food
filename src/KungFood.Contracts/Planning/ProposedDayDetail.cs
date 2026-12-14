namespace KungFood.Contracts;

/// <summary>What is proposed for one day.</summary>
/// <param name="Day">The calendar date, <c>yyyy-MM-dd</c>.</param>
/// <param name="Pick">The recipe proposed for the day; left out when no recipe is left.</param>
/// <param name="Alternates">Up to two more recipes that could take the day; none when no recipe is left.</param>
/// <param name="Eaters">Who the day was proposed for, to pass on when the recipe is added.</param>
/// <param name="BudgetMinutes">The time limit the day was proposed for; left out when there was none.</param>
public sealed record ProposedDayDetail(
    DateOnly Day,
    ProposedRecipeDetail? Pick,
    IReadOnlyList<ProposedRecipeDetail> Alternates,
    IReadOnlyList<PlannedEaterDetail> Eaters,
    int? BudgetMinutes
);
