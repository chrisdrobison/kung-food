namespace KungFood.DataSources.Postgres.RecipeComments;

public sealed class RecipeComment
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public Guid CookbookId { get; set; }

    public Guid RecipeId { get; set; }

    public string Text { get; set; } = "";

    /// <summary>An account id. Not a foreign key: the comment outlives the account.</summary>
    public Guid WrittenBy { get; set; }

    /// <summary>A household id. Not a foreign key: the comment outlives the household.</summary>
    public Guid WrittenByHouseholdId { get; set; }

    public DateTimeOffset WrittenAt { get; set; }
}
