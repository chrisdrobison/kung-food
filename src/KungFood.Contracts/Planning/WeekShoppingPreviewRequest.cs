namespace KungFood.Contracts;

/// <summary>What to preview on the shopping list.</summary>
/// <param name="MealIds">The ids of the planned meals to put on, which may be none. Meals with no recipe, or a deleted one, are skipped.</param>
/// <param name="LeaveOutPantry">True to keep off the list the lines the pantry covers, as when adding the week. Absent means false.</param>
/// <param name="RecipeId">A recipe held over the week, put on after the meals at 1 times. Absent for none.</param>
public sealed record WeekShoppingPreviewRequest(
    IReadOnlyList<Guid> MealIds,
    bool LeaveOutPantry = false,
    Guid? RecipeId = null
);
