using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A meal planned for a day.</summary>
/// <param name="Id">The planned meal's id.</param>
/// <param name="Day">The calendar date it is planned for, <c>yyyy-MM-dd</c>, a day of the week.</param>
/// <param name="Position">Its place in the day, from 0 without gaps.</param>
/// <param name="Kind">A recipe or eating out.</param>
/// <param name="RecipeGone">True for a recipe meal whose recipe was deleted. The meal stays and only a removal is left.</param>
/// <param name="Scale">The factor the recipe is cooked at, exact. 1 for eating out.</param>
/// <param name="EaterIds">The planned eaters who are still in the household, by the order of the week's `eaters`.</param>
/// <param name="Everyone">True when <paramref name="EaterIds"/> is all the household's eaters.</param>
/// <param name="RecipeId">The recipe's id. Absent for eating out.</param>
/// <param name="Title">The recipe's title: its current one, or the one kept when the meal was planned once <paramref name="RecipeGone"/>. Absent for eating out.</param>
/// <param name="Note">The meal's note. Absent when none.</param>
public sealed record PlannedMealDetail(
    Guid Id,
    DateOnly Day,
    int Position,
    PlannedMealType Kind,
    bool RecipeGone,
    Fraction Scale,
    IReadOnlyList<Guid> EaterIds,
    bool Everyone,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? RecipeId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Title = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note = null
);
