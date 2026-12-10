namespace KungFood.DataSources.Postgres.CookLog;

/// <summary>An eater's verdict on an entry. The eater is not a foreign key: the verdict outlives the eater, with the name they had.</summary>
public sealed class CookLogVerdict
{
    public Guid HouseholdId { get; set; }

    public Guid EntryId { get; set; }

    public Guid EaterId { get; set; }

    public string EaterName { get; set; } = "";

    public Domain.CookLog.Verdict Verdict { get; set; }

    public string? Note { get; set; }
}
