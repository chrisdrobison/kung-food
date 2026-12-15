namespace KungFood.Domain.Pantry;

/// <summary>The pantry as it is read: locations in the household's order, each with its stock by food name, and the version.</summary>
public sealed record PantryView(IReadOnlyList<PantryLocationView> Locations, long Version);
