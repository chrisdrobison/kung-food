namespace KungFood.Domain.Shopping;

/// <summary>A line ready to go on the list: the item it belongs to by food (or alone when <paramref name="FoodId"/> is null) and what it adds.</summary>
public sealed record ShoppingEntry(string? FoodId, string Text, ShoppingContribution Contribution);
