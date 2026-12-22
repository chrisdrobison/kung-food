using KungFood.Domain.Households;

namespace KungFood.Application.Menus;

/// <summary>Replaces a dish's scale.</summary>
public sealed record UpdateMenuDish(
    Caller Caller,
    Guid MenuId,
    Guid DishId,
    long? ScaleNumerator,
    long? ScaleDenominator
) : IHouseholdScoped;
