namespace KungFood.DataSources.Postgres.Pantry;

/// <summary>A place the household keeps food. Its name is unique in the household ignoring case.</summary>
public sealed class PantryLocation
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public string Name { get; set; } = "";

    public int Position { get; set; }
}
