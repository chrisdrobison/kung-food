namespace KungFood.DataSources.Postgres.Recipes;

public sealed class RecipeVersion
{
    public Guid HouseholdId { get; set; }

    public Guid RecipeId { get; set; }

    public int Version { get; set; }

    public Guid SavedBy { get; set; }

    public DateTimeOffset SavedAt { get; set; }

    public string Snapshot { get; set; } = "";
}
