namespace KungFood.Domain.Pantry;

/// <summary>What is stocked: a catalogue food, or the member's own words. Exactly one is set.</summary>
public sealed record PantryItem(string? FoodId, string? OwnName);
