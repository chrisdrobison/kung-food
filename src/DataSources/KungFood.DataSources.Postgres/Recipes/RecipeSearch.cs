using NpgsqlTypes;

namespace KungFood.DataSources.Postgres.Recipes;

/// <summary>
/// What a recipe is searched by, one row per recipe, written in the transaction that saves the recipe (never by EF).
/// <see cref="Title"/> and <see cref="Text"/> are lower case and without accents; <see cref="Vector"/> is weighted
/// A for the title, B for the ingredient lines and C for the notes and steps.
/// </summary>
public sealed class RecipeSearch
{
    public Guid HouseholdId { get; set; }

    public Guid RecipeId { get; set; }

    public string Title { get; set; } = "";

    public string Text { get; set; } = "";

    public NpgsqlTsVector Vector { get; set; } = NpgsqlTsVector.Empty;
}
