using KungFood.Domain.Households;

namespace KungFood.Application.Shopping;

/// <summary>
/// Puts a recipe's ingredient lines on the list at an exact scale, leaving out the lines in <paramref name="LeftOut"/> (line ids).
/// A scale with neither part is 1. Adding a recipe that is already on the list replaces its earlier share.
/// </summary>
public sealed record AddRecipeToShoppingList(
    Caller Caller,
    Guid RecipeId,
    long? ScaleNumerator,
    long? ScaleDenominator,
    IReadOnlyList<Guid> LeftOut
) : IHouseholdScoped;
