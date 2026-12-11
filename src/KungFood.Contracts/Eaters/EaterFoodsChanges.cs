namespace KungFood.Contracts;

/// <summary>The foods an eater does not eat. The list replaces what is there.</summary>
/// <param name="Foods">At most 50, each catalogue food once. Empty or omitted means none.</param>
public sealed record EaterFoodsChanges(IReadOnlyList<EaterFoodRequest>? Foods);
