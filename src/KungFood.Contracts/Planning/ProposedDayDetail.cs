namespace KungFood.Contracts;

/// <summary>What is proposed for one day.</summary>
/// <param name="Day">The calendar date, <c>yyyy-MM-dd</c>.</param>
/// <param name="Pick">The recipe proposed for the day; left out when no recipe is left.</param>
/// <param name="Alternates">Up to two more recipes that could take the day; none when no recipe is left.</param>
public sealed record ProposedDayDetail(
    DateOnly Day,
    ProposedRecipeDetail? Pick,
    IReadOnlyList<ProposedRecipeDetail> Alternates
);
