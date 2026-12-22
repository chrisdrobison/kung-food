namespace KungFood.DataSources.Postgres.Households;

/// <summary>Tells an account that a household was deleted; belongs to no household.</summary>
public sealed class HouseholdDeletionNotice
{
    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    public string HouseholdName { get; set; } = "";

    public string DeletedBy { get; set; } = "";

    public DateTimeOffset DeletedAt { get; set; }
}
