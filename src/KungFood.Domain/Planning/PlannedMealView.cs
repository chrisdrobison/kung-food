using KungFood.Domain.Eaters;
using KungFood.Domain.RecipePhotos;

namespace KungFood.Domain.Planning;

/// <summary>
/// A planned meal as it is read. <paramref name="Title"/> is the recipe's current title, or the one kept when planned once <paramref name="RecipeGone"/>;
/// null for eating out. <paramref name="EaterIds"/> are the planned eaters who are still in the household; <paramref name="Everyone"/> says they are all of it.
/// For leftovers, <paramref name="Title"/>, <paramref name="RecipeId"/> and <paramref name="RecipeGone"/> are those of the meal they are of, and
/// <paramref name="SourceDay"/> is the day it is cooked. For a recipe meal, <paramref name="LeftoverIds"/> are the leftovers of it.
/// <paramref name="FoodConflicts"/> are the foods of the meal's recipe that its own eaters do not eat; none for eating out and a gone recipe.
/// <paramref name="Outcome"/> is how the meal went: <paramref name="Entry"/> is the cook log entry that answers it when cooked.
/// <paramref name="Photo"/> and <paramref name="ShownMinutes"/> are those of the recipe (for leftovers, the photo only).
/// </summary>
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
);
