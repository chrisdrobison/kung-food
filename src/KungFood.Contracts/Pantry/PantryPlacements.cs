namespace KungFood.Contracts;

/// <summary>Foods to have in locations, in one change.</summary>
/// <param name="Entries">1 to 100 entries; a food at most once per location.</param>
public sealed record PantryPlacements(IReadOnlyList<PantryPlacement>? Entries);
