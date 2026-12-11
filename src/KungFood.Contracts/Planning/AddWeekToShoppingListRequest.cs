namespace KungFood.Contracts;

/// <summary>The meals of a week to put on the shopping list.</summary>
/// <param name="MealIds">The ids of the planned meals to add, at least one. Their recipes go on once each, at the sum of their scales.</param>
public sealed record AddWeekToShoppingListRequest(IReadOnlyList<Guid> MealIds);
