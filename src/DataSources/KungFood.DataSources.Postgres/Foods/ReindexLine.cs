namespace KungFood.DataSources.Postgres.Foods;

/// <summary>One ingredient line as the reindex reads it, across households.</summary>
internal sealed class ReindexLine
{
    public Guid HouseholdId { get; set; }

    public Guid RecipeId { get; set; }

    public Guid LineId { get; set; }

    public string Text { get; set; } = "";

    public string? Food { get; set; }
}
