namespace KungFood.Domain.Pantry;

/// <summary>
/// A household's pantry: its locations in the household's order. The version is 0 for a pantry nobody has used and goes up by one with
/// every change that is kept.
/// </summary>
public sealed record HouseholdPantry(IReadOnlyList<PantryLocation> Locations, long Version = 0)
{
    public static HouseholdPantry Empty { get; } = new([]);
}
