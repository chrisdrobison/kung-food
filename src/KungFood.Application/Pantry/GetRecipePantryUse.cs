using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>
/// Reads what the pantry might hold after the caller's household cooks a recipe at a scale, as an exact fraction (1 when neither part
/// is given). Changes nothing.
/// </summary>
public sealed record GetRecipePantryUse(
    Caller Caller,
    Guid RecipeId,
    long? ScaleNumerator,
    long? ScaleDenominator
) : IHouseholdScoped;
