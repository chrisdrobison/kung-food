namespace KungFood.DataSources.Postgres.CookbookActivity;

/// <summary>How far one person has seen the activity of a cookbook. It sits in the household of the person who looked, not in the one that has the cookbook.</summary>
public sealed class CookbookActivityRead
{
    /// <summary>The household of the person who looked.</summary>
    public Guid HouseholdId { get; set; }

    public Guid AccountId { get; set; }

    /// <summary>The household that has the cookbook.</summary>
    public Guid OwnerHouseholdId { get; set; }

    public Guid CookbookId { get; set; }

    public DateTimeOffset SeenThrough { get; set; }
}
