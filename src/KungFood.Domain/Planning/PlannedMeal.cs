using KungFood.Kitchen;

namespace KungFood.Domain.Planning;

/// <summary>
/// One meal on a day of a week plan. <paramref name="Position"/> is its place in the day from 0 without gaps.
/// A recipe meal keeps <paramref name="RecipeTitle"/> as it was when planned, so a deleted recipe can still be named; it has no foreign key to the recipe.
/// <paramref name="Scale"/> is the exact factor the recipe is cooked at (1 for eating out and for leftovers). <paramref name="EaterIds"/> are the eaters eating, as chosen when planned.
/// Leftovers have no recipe of their own: <paramref name="LeftoversOf"/> is the id of the recipe meal in the same week they are of.
/// <paramref name="SkippedAt"/> is when the member said the recipe meal was not cooked, null when they did not.
/// </summary>
public sealed record PlannedMeal(
    Guid Id,
    DateOnly Day,
    int Position,
    PlannedMealKind Kind,
    Guid? RecipeId,
    string? RecipeTitle,
    Rational Scale,
    IReadOnlyList<Guid> EaterIds,
    string? Note,
    Guid? LeftoversOf = null,
    DateTimeOffset? SkippedAt = null
);
