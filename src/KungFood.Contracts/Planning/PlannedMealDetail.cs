using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A meal planned for a day.</summary>
/// <param name="Id">The planned meal's id.</param>
/// <param name="Day">The calendar date it is planned for, <c>yyyy-MM-dd</c>, a day of the week.</param>
/// <param name="Position">Its place in the day, from 0 without gaps.</param>
/// <param name="Kind">A recipe, eating out, leftovers, or something else the member named.</param>
/// <param name="RecipeGone">True for a recipe meal, or leftovers of one, whose recipe was deleted. The meal stays and only a removal is left.</param>
/// <param name="Scale">The factor the recipe is cooked at, exact. 1 for every other kind.</param>
/// <param name="EaterIds">The planned eaters who are still in the household, by the order of the week's `eaters`.</param>
/// <param name="Everyone">True when <paramref name="EaterIds"/> is all the household's eaters.</param>
/// <param name="FoodConflicts">Foods of the meal's recipe, or for leftovers of the recipe of the meal they are of, that the meal's own eaters do not eat: allergies first, then foods avoided, by food then eater name. Empty for a meal with no recipe and when the recipe is gone.</param>
/// <param name="Outcome">How the meal went. None for a meal that is not a recipe meal, and for a recipe meal nobody answered.</param>
/// <param name="Shopped">True for a recipe meal that was last put on the shopping list at the scale it has now. False for other kinds.</param>
/// <param name="RecipeId">The recipe's id; for leftovers, the recipe of the meal they are of. Absent for eating out, custom and leftovers that name no meal.</param>
/// <param name="Title">The recipe's title: its current one, or the one kept when the meal was planned once <paramref name="RecipeGone"/>; for leftovers, that of the meal they are of; for custom, the one the member typed. Absent for eating out and leftovers that name no meal.</param>
/// <param name="Note">The meal's note. Absent when none.</param>
/// <param name="LeftoversOf">For leftovers, the id of the recipe meal they are of. Absent when they name none, and for other meals.</param>
/// <param name="SourceDay">For leftovers, the day the meal they are of is cooked, <c>yyyy-MM-dd</c>. Absent when they name none, and for other meals.</param>
/// <param name="LeftoverIds">For a recipe meal with leftovers, their ids by day then position; they go with it when it is removed. Absent when it has none, and for other meals.</param>
/// <param name="Photo">The recipe's photo; for leftovers, that of the recipe of the meal they are of. Absent for a meal with no recipe, when the recipe is gone and when it has none.</param>
/// <param name="TotalMinutes">The recipe's total time in minutes, or when it has none but has both prep and cook time, their sum, as the recipe list shows. Absent for every kind but recipe, a gone recipe and a recipe with no time.</param>
public sealed record PlannedMealDetail(
    Guid Id,
    DateOnly Day,
    int Position,
    PlannedMealType Kind,
    bool RecipeGone,
    Fraction Scale,
    IReadOnlyList<Guid> EaterIds,
    bool Everyone,
    IReadOnlyList<RecipeFoodConflictDetail> FoodConflicts,
    PlannedOutcomeDetail Outcome,
    bool Shopped,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? RecipeId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Title = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        Guid? LeftoversOf = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        DateOnly? SourceDay = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        IReadOnlyList<Guid>? LeftoverIds = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        RecipePhotoDetail? Photo = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? TotalMinutes = null
);
