using KungFood.Domain.Eaters;
using KungFood.Domain.RecipePhotos;

namespace KungFood.Domain.Planning;

/// <summary>A planned meal as it is read, against the household's current recipes and eaters.</summary>
/// <param name="Title">The current recipe title, or the one kept when planned once the recipe is gone; what was typed for a custom
/// meal; null for eating out and for leftovers that name no meal.</param>
/// <param name="RecipeGone">Whether the recipe was deleted.</param>
/// <param name="EaterIds">The planned eaters still in the household.</param>
/// <param name="Everyone">Whether they are the whole household.</param>
/// <param name="FoodConflicts">The foods of the recipe that this meal's eaters do not eat.</param>
/// <param name="RecipeId">The recipe; for leftovers, that of the meal they are of.</param>
/// <param name="SourceDay">For leftovers of a named meal, the day the meal they are of is cooked.</param>
/// <param name="LeftoverIds">For a recipe meal, the leftovers of it.</param>
/// <param name="Outcome">How the meal went.</param>
/// <param name="Entry">The cook log entry that answers it, when cooked.</param>
/// <param name="Photo">The recipe's photo, for leftovers too.</param>
/// <param name="ShownMinutes">The recipe's time; null for leftovers.</param>
public sealed record PlannedMealView(
    PlannedMeal Meal,
    string? Title,
    bool RecipeGone,
    IReadOnlyList<Guid> EaterIds,
    bool Everyone,
    IReadOnlyList<RecipeFoodConflict> FoodConflicts,
    Guid? RecipeId = null,
    DateOnly? SourceDay = null,
    IReadOnlyList<Guid>? LeftoverIds = null,
    PlannedOutcome Outcome = PlannedOutcome.None,
    CookLog.CookLogEntry? Entry = null,
    RecipePhoto? Photo = null,
    int? ShownMinutes = null
)
{
    /// <summary>Whether the meal is on the shopping list at the scale it has now.</summary>
    public bool Shopped => Meal.Shopped;
}
