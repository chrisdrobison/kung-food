namespace KungFood.DataSources.Postgres.Recipes;

public sealed class RecipeVersion
{
    public Guid HouseholdId { get; set; }

    public Guid RecipeId { get; set; }

    public int Version { get; set; }

    public Guid SavedBy { get; set; }

    public DateTimeOffset SavedAt { get; set; }

    /// <summary>The household of <see cref="SavedBy"/> when it is not the household that has the recipe; null otherwise.</summary>
    public Guid? SavedByHouseholdId { get; set; }

    /// <summary>Whether the save only renamed a tag across the household's recipes.</summary>
    public bool TagsOnly { get; set; }

    public string Snapshot { get; set; } = "";
}
