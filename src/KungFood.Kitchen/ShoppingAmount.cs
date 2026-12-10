namespace KungFood.Kitchen;

/// <summary>
/// What a food on a shopping list comes to. <paramref name="Parts"/> are exact quantities, one per dimension in the order mass, volume, count,
/// or a single total in grams that is an estimate (<paramref name="Estimate"/>). Empty when no line states an amount.
/// </summary>
public sealed record ShoppingAmount(IReadOnlyList<Quantity> Parts, bool Estimate);
