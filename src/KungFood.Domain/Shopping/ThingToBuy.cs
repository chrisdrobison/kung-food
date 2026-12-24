using KungFood.Kitchen;

namespace KungFood.Domain.Shopping;

/// <summary>One thing some ingredient lines need: what they come to, and their ids.</summary>
public sealed record ThingToBuy(
    string Text,
    string? FoodId,
    ShoppingAmount Amount,
    IReadOnlyList<Guid> LineIds
);
