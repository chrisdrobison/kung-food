using KungFood.Domain.Households;

namespace KungFood.Application.Planning;

/// <summary>
/// Replaces a planned meal's scale, eaters and note. A scale with neither part is 1; no <paramref name="EaterIds"/> means all the household's eaters.
/// </summary>
public sealed record ChangePlannedMeal(
    Caller Caller,
    DateOnly Monday,
    Guid MealId,
    long? ScaleNumerator,
    long? ScaleDenominator,
    IReadOnlyList<Guid>? EaterIds,
    string? Note
) : IHouseholdScoped;
