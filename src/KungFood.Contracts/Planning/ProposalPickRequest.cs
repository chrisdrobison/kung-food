namespace KungFood.Contracts;

/// <summary>A recipe to put on a day.</summary>
/// <param name="Day">The calendar date, <c>yyyy-MM-dd</c>, a day of the week.</param>
/// <param name="RecipeId">The recipe's id.</param>
/// <param name="EaterIds">Who eats it; leave out for everyone in the household. Not empty, each once, each in the household.</param>
public sealed record ProposalPickRequest(
    DateOnly Day,
    Guid RecipeId,
    IReadOnlyList<Guid>? EaterIds = null
);
