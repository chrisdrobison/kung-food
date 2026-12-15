namespace KungFood.DataSources.Postgres.Pantry;

/// <summary>A household's pantry, made on first use. Its row is what a change locks to run one at a time.</summary>
public sealed class HouseholdPantry
{
    public Guid HouseholdId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public long Version { get; set; }
}
