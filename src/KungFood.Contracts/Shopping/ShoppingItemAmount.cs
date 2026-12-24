namespace KungFood.Contracts;

/// <summary>The amount to buy, set by the household. All left out puts the sum of the contributions back.</summary>
/// <param name="Quantity">The amount, exact and above 0, with a numerator and a denominator of at most 1,000,000,000.</param>
/// <param name="QuantityTo">The top of a range, not below `quantity`, with the same limits.</param>
/// <param name="Unit">A unit code such as `g` or `cup`. Left out for a count. Only with `quantity`.</param>
public sealed record ShoppingItemAmount(
    Fraction? Quantity = null,
    Fraction? QuantityTo = null,
    string? Unit = null
);
