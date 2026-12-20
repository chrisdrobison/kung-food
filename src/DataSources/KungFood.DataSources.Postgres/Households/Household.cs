namespace KungFood.DataSources.Postgres.Households;

public sealed class Household
{
    public Guid Id { get; set; }

    public string Name { get; set; } = "";

    public DateTimeOffset? CreatedAt { get; set; }

    public decimal? ModelBudgetUsd { get; set; }

    // Whole megabytes; 0 is no limit, null is never saved.
    public int? StorageQuotaMb { get; set; }

    public DateTimeOffset? SuspendedAt { get; set; }

    public DateTimeOffset? DeletingAt { get; set; }

    public List<Member> Members { get; set; } = [];
}
