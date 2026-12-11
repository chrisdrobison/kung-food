namespace KungFood.Contracts;

/// <summary>Where a planned meal goes.</summary>
/// <param name="Day">The calendar date, <c>yyyy-MM-dd</c>, a day of the meal's week.</param>
/// <param name="Position">The place the meal takes in that day, counting the day without it, from 0. A position past the end puts it last.</param>
public sealed record PlannedMealPlace(DateOnly Day, int Position);
