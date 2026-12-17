namespace KungFood.DataSources.Postgres.Cookbooks;

/// <summary>A recipe's place in a cookbook. Positions run from 0 without gaps.</summary>
public sealed class CookbookRecipe
{
    public Guid HouseholdId { get; set; }

    public Guid CookbookId { get; set; }

    public Guid RecipeId { get; set; }

    public int Position { get; set; }

    /// <summary>When the recipe was put in the cookbook; null when it was put there before this was kept, or by a restore.</summary>
    public DateTimeOffset? AddedAt { get; set; }

    /// <summary>An account id, set with <see cref="AddedAt"/>. Not a foreign key: the entry outlives the account.</summary>
    public Guid? AddedBy { get; set; }
}
