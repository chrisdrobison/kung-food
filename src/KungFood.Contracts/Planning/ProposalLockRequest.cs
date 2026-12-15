namespace KungFood.Contracts;

/// <summary>A proposed pick to keep.</summary>
/// <param name="Day">The calendar date, <c>yyyy-MM-dd</c>; one of the request's `days`, named once.</param>
/// <param name="RecipeId">The recipe kept for that day, as an earlier answer proposed it.</param>
public sealed record ProposalLockRequest(DateOnly Day, Guid RecipeId);
