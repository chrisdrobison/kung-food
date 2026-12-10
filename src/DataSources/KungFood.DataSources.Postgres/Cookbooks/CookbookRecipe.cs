namespace KungFood.DataSources.Postgres.Cookbooks;

/// <summary>A recipe's place in a cookbook. Positions run from 0 without gaps.</summary>
public sealed class CookbookRecipe
{
    public Guid HouseholdId { get; set; }

    public Guid CookbookId { get; set; }

    public Guid RecipeId { get; set; }

    public int Position { get; set; }
}
