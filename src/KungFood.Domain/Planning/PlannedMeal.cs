using KungFood.Kitchen;

namespace KungFood.Domain.Planning;

/// <summary>One meal on a day of a week plan.</summary>
/// <param name="Position">Its place in the day, from 0 without gaps.</param>
/// <param name="RecipeTitle">The recipe's title when planned, so a deleted recipe can still be named.</param>
/// <param name="Scale">The exact factor the recipe is cooked at; 1 for eating out and leftovers.</param>
/// <param name="EaterIds">The eaters chosen when it was planned.</param>
/// <param name="LeftoversOf">For leftovers, the recipe meal of the same week they are of.</param>
/// <param name="SkippedAt">When the member said the recipe meal was not cooked.</param>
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
