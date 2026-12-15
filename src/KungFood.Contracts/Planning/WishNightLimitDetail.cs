namespace KungFood.Contracts;

/// <summary>A wish that a night take no more than some minutes.</summary>
/// <param name="Day">The day, <c>yyyy-MM-dd</c>, one of the request's `days`.</param>
/// <param name="Minutes">The most minutes, 5 to 600; the `budgetMinutes` of that night in a proposal request.</param>
public sealed record WishNightLimitDetail(DateOnly Day, int Minutes);
