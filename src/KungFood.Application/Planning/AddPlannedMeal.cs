using KungFood.Domain.Households;
using KungFood.Domain.Planning;

namespace KungFood.Application.Planning;

/// <summary>Puts a recipe, eating-out, leftovers or custom meal at the end of a day of a week.</summary>
/// <param name="Monday">The week's Monday.</param>
/// <param name="RecipeId">The recipe, for a recipe meal only.</param>
/// <param name="LeftoversOf">For leftovers, the recipe meal of the same week they are of, when one is named; a scale given with it is set on that meal.</param>
/// <param name="EaterIds">Who eats; null means all the household's eaters.</param>
/// <param name="Title">What a custom meal is called, for that kind only.</param>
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
    long? SourceScaleDenominator = null,
    string? Title = null
) : IHouseholdScoped;
