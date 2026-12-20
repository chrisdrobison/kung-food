using KungFood.Domain.Households;

namespace KungFood.Application.Menus;

/// <summary>Puts a recipe last on a menu. Neither scale part given means 1; otherwise both, as <c>AddPlannedMeal</c> takes it.</summary>
public sealed record AddMenuDish(
    Caller Caller,
    Guid MenuId,
    Guid RecipeId,
    long? ScaleNumerator,
    long? ScaleDenominator
) : IHouseholdScoped;
