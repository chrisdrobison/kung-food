using KungFood.Domain.Households;
using KungFood.Domain.Planning;

namespace KungFood.Application.Planning;

/// <summary>Puts a recipe, eating-out or leftovers meal at the end of a day of a week.</summary>
/// <param name="Monday">The week's Monday.</param>
/// <param name="RecipeId">The recipe, for a recipe meal only.</param>
/// <param name="LeftoversOf">For leftovers, the recipe meal of the same week they are of; a scale given with it is set on that meal.</param>
/// <param name="EaterIds">Who eats; null means all the household's eaters.</param>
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
