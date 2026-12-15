namespace KungFood.Contracts;

/// <summary>The household's pantry.</summary>
/// <param name="Locations">The locations in the household's order. Empty for a household that added none.</param>
/// <param name="Version">Starts at 0 for a pantry nobody has used and goes up by one with every change that is kept. A notice that carries a version no higher than this one has already been caught up with.</param>
public sealed record PantryDetail(IReadOnlyList<PantryLocationDetail> Locations, long Version);
