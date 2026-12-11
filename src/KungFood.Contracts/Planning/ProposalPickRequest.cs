namespace KungFood.Contracts;

/// <summary>A recipe to put on a day.</summary>
/// <param name="Day">The calendar date, <c>yyyy-MM-dd</c>, a day of the week.</param>
/// <param name="RecipeId">The recipe's id.</param>
public sealed record ProposalPickRequest(DateOnly Day, Guid RecipeId);
