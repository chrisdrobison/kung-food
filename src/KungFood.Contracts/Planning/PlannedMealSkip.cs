namespace KungFood.Contracts;

/// <summary>Whether a planned meal was not cooked.</summary>
/// <param name="Skipped">True to say the meal was not cooked, false to take that back.</param>
/// <param name="Today">The caller's own date, <c>yyyy-MM-dd</c>. Needed to skip: a meal cannot be skipped before its day. The server does not know what day it is where the household lives.</param>
public sealed record PlannedMealSkip(bool Skipped, DateOnly Today);
