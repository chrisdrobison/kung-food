namespace KungFood.Domain.Planning;

/// <summary>
/// The proposal for one day: a pick and up to two alternates, none when no recipe is left, with the night it was made for:
/// who eats and the time budget in minutes, if any.
/// </summary>
public sealed record ProposedDay(
    DateOnly Day,
    ProposedRecipe? Pick,
    IReadOnlyList<ProposedRecipe> Alternates,
    IReadOnlyList<ProposedEater> Eaters,
    int? BudgetMinutes
);
