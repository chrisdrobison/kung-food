namespace KungFood.Domain.Shopping;

/// <summary>A line ready to go on the list: the item it belongs to by food (or alone when <paramref name="FoodId"/> is null) and what it adds. <paramref name="LineId"/> is the ingredient line it comes from, null for a typed one.</summary>
public sealed record ShoppingEntry(
    string? FoodId,
    string Text,
    ShoppingContribution Contribution,
    Guid? LineId = null
);
