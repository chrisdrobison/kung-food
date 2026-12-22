namespace KungFood.DataSources.Postgres.Recipes;

/// <summary>One row of a query for ingredient lines.</summary>
internal sealed class RecipeLineRow
{
    public Guid RecipeId { get; set; }

    public Guid LineId { get; set; }

    public string Text { get; set; } = "";

    public string? Food { get; set; }

    public Guid? SubRecipeId { get; set; }
}
