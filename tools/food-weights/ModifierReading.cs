namespace KungFood.FoodWeights;

/// <summary>What a USDA <c>modifier</c> means: the portions it states, or why it states none.</summary>
public sealed record ModifierReading(IReadOnlyList<ModifierPortion> Portions, DropReason? Dropped)
{
    public static ModifierReading Drop(DropReason reason) => new([], reason);
}
