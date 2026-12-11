namespace KungFood.DataSources.Postgres.Recipes;

/// <summary>One row of the query for every ingredient line of a household.</summary>
internal sealed class RecipeLineRow
{
    public Guid RecipeId { get; set; }

    public Guid LineId { get; set; }

    public string Text { get; set; } = "";

    public string? Food { get; set; }
}
