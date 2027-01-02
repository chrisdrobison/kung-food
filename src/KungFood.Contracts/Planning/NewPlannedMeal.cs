using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A meal to put at the end of a day.</summary>
/// <param name="Day">The calendar date, <c>yyyy-MM-dd</c>, a day of the week in the address.</param>
/// <param name="Kind">A recipe, which needs `recipeId`; eating out or leftovers, which must not have one; or custom, which needs `title` and no `recipeId`.</param>
/// <param name="RecipeId">The recipe's id.</param>
/// <param name="Scale">The factor the recipe is cooked at, exact. Omitted means 1. Above 0, each part at most 1,000,000.</param>
/// <param name="EaterIds">Who is eating. Omitted means all the household's eaters. At least one, each in the household.</param>
/// <param name="Note">A short note, at most 200 characters. Omitted or blank means none.</param>
/// <param name="LeftoversOf">For leftovers, optionally the id of a recipe meal of the same week they are of; they must then come after it, on a later day or later in the same day. Not for other kinds.</param>
/// <param name="SourceScale">For leftovers with `leftoversOf`, the scale to set the meal they are of to in the same change, exact, above 0, each part at most 1,000,000. Omitted leaves that meal as it is. Not for other kinds.</param>
/// <param name="Title">For custom, what it is: 1 to 100 characters once trimmed and with inner white space collapsed. Not for other kinds.</param>
public sealed record NewPlannedMeal(
    DateOnly Day,
    PlannedMealType Kind,
    Guid? RecipeId = null,
    Fraction? Scale = null,
    IReadOnlyList<Guid>? EaterIds = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        Guid? LeftoversOf = null,
    Fraction? SourceScale = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Title = null
);
