namespace KungFood.DataSources.Postgres.Planning;

/// <summary>A household's plan for one week, named by its Monday. Made by the first meal planned in the week; its row is what changes lock to run one at a time.</summary>
public sealed class WeekPlan
{
    public Guid HouseholdId { get; set; }

    public DateOnly Monday { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? AddedToShoppingAt { get; set; }
}
