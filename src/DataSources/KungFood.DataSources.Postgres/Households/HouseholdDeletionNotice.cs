namespace KungFood.DataSources.Postgres.Households;

// Belongs to the account that is told, not to a household: the household it names is gone.
public sealed class HouseholdDeletionNotice
{
    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    public string HouseholdName { get; set; } = "";

    public string DeletedBy { get; set; } = "";

    public DateTimeOffset DeletedAt { get; set; }
}
