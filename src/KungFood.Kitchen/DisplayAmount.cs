namespace KungFood.Kitchen;

/// <param name="Terms">At most two terms, largest first. Empty for a pinch.</param>
/// <param name="IsExact">True when the terms add up to the scaled amount with no rounding.</param>
public sealed record DisplayAmount(
    DisplayForm Form,
    IReadOnlyList<DisplayTerm> Terms,
    bool IsExact
);
