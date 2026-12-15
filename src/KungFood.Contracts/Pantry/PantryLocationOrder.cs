namespace KungFood.Contracts;

/// <summary>The household's locations in the order they are to be shown.</summary>
/// <param name="LocationIds">Every location of the household once.</param>
public sealed record PantryLocationOrder(IReadOnlyList<Guid>? LocationIds);
