namespace KungFood.DataSources.Postgres.CookLog;

/// <summary>One time a recipe was cooked. The scale is an exact fraction.</summary>
public sealed class CookLogEntry
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public Guid RecipeId { get; set; }

    public DateOnly CookedOn { get; set; }

    public long ScaleNumerator { get; set; }

    public long ScaleDenominator { get; set; }

    public string? Note { get; set; }

    public Guid RecordedBy { get; set; }

    public DateTimeOffset RecordedAt { get; set; }

    /// <summary>The planned meal the entry answers. Not a foreign key: removing the meal from the plan keeps the entry.</summary>
    public Guid? PlannedMealId { get; set; }
}
