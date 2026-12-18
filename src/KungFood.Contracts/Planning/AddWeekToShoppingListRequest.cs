namespace KungFood.Contracts;

/// <summary>The meals of a week to put on the shopping list.</summary>
/// <param name="MealIds">The ids of the planned meals to add, at least one. Their recipes go on once each, at the sum of their scales.</param>
/// <param name="LeaveOutPantry">True to keep off the list the lines the pantry covers: a food that is have or low in some location, and a spice, oil or fat or baking staple it does not list as out. Amounts are not compared. Absent means false.</param>
public sealed record AddWeekToShoppingListRequest(
    IReadOnlyList<Guid> MealIds,
    bool LeaveOutPantry = false
);
