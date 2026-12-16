namespace KungFood.DataSources.Postgres.Recipes;

/// <summary>One row of the list query.</summary>
internal sealed class RecipeListRow
{
    public Guid Id { get; set; }

    public string Title { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }

    public string[] Tags { get; set; } = [];

    public int? TotalMinutes { get; set; }

    public int? PrepMinutes { get; set; }

    public int? CookMinutes { get; set; }
}
