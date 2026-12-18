using KungFood.Kitchen;

namespace KungFood.Domain.Shopping;

/// <summary>
/// What one ingredient line adds to a shopping item. <paramref name="Quantity"/> is the exact amount to buy, already multiplied by
/// <paramref name="Scale"/>, the exact factor the line's amount was multiplied by (for a linked recipe's line, the recipe's scale times the link's factor); it is null for a line with no amount. A hand-added item has
/// no recipe.
/// </summary>
public sealed record ShoppingContribution(
    Guid Id,
    Guid? RecipeId,
    string? RecipeTitle,
    string LineText,
    Quantity? Quantity,
    Rational Scale
);
