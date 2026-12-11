using KungFood.Domain.Households;
using KungFood.Domain.Planning;

namespace KungFood.Application.Planning;

/// <summary>
/// Puts a meal at the end of a day of the week that starts on <paramref name="Monday"/>. A recipe meal needs <paramref name="RecipeId"/> and
/// takes a scale (neither part is 1); an eating-out meal has no recipe. A leftovers meal needs <paramref name="LeftoversOf"/>, a recipe meal of
/// the same week, and may carry the scale to set that meal to in the same change (both parts, or neither to leave it as it is).
/// No <paramref name="EaterIds"/> means all the household's eaters.
/// </summary>
public sealed record AddPlannedMeal(
    Caller Caller,
    DateOnly Monday,
    DateOnly Day,
    PlannedMealKind Kind,
    Guid? RecipeId,
    long? ScaleNumerator,
    long? ScaleDenominator,
    IReadOnlyList<Guid>? EaterIds,
    string? Note,
    Guid? LeftoversOf = null,
    long? SourceScaleNumerator = null,
    long? SourceScaleDenominator = null
) : IHouseholdScoped;
