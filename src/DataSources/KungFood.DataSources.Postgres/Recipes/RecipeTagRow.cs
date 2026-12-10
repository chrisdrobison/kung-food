namespace KungFood.DataSources.Postgres.Recipes;

/// <summary>One row of the tag query: a tag key's chosen label and how many recipes have it.</summary>
internal sealed class RecipeTagRow
{
    public string Label { get; set; } = "";

    public int Count { get; set; }
}
