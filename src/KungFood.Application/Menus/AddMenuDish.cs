using KungFood.Domain.Households;

namespace KungFood.Application.Menus;

/// <summary>Puts a recipe on a menu, last unless a position is given. Neither scale part given means the starting scale; otherwise both, as <c>AddPlannedMeal</c> takes it.</summary>
public sealed record AddMenuDish(
    Caller Caller,
    Guid MenuId,
    Guid RecipeId,
    long? ScaleNumerator,
    long? ScaleDenominator,
    int? Position = null
) : IHouseholdScoped;
