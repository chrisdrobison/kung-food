namespace KungFood.DataSources.Postgres.Shopping;

/// <summary>A household's shopping list, made on first use. Its row is what a change locks to run one at a time.</summary>
public sealed class ShoppingList
{
    public Guid HouseholdId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public long Version { get; set; }
}
