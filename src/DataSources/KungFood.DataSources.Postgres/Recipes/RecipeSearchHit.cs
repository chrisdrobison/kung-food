namespace KungFood.DataSources.Postgres.Recipes;

/// <summary>One row of the search query: the recipe and the text of the part that matched, if not the title.</summary>
internal sealed class RecipeSearchHit
{
    public Guid Id { get; set; }

    public string Title { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }

    public string[] Tags { get; set; } = [];

    public string? MatchKind { get; set; }

    public string? MatchText { get; set; }

    public int? TotalMinutes { get; set; }

    public int? PrepMinutes { get; set; }

    public int? CookMinutes { get; set; }
}
