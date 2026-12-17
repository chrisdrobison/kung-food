namespace KungFood.DataSources.Postgres.Cookbooks;

/// <summary>A recipe's place in a cookbook. Positions run from 0 without gaps, except where a recipe was deleted from the household.</summary>
public sealed class CookbookRecipe
{
    public Guid HouseholdId { get; set; }

    public Guid CookbookId { get; set; }

    public Guid RecipeId { get; set; }

    /// <summary>Where the recipe sits in the whole cookbook's order: those in no section first, then each section's.</summary>
    public int Position { get; set; }

    /// <summary>The section the recipe is in; null when it is in none.</summary>
    public Guid? SectionId { get; set; }

    /// <summary>When the recipe was put in the cookbook; null when it was put there before this was kept, or by a restore.</summary>
    public DateTimeOffset? AddedAt { get; set; }

    /// <summary>An account id, set with <see cref="AddedAt"/>. Not a foreign key: the entry outlives the account.</summary>
    public Guid? AddedBy { get; set; }
}
