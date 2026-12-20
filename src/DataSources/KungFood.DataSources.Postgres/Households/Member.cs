using KungFood.DataSources.Postgres.Accounts;

namespace KungFood.DataSources.Postgres.Households;

public sealed class Member
{
    public Guid HouseholdId { get; set; }

    public Guid AccountId { get; set; }

    public Account Account { get; set; } = null!;

    public Domain.Households.HouseholdRole Role { get; set; }

    /// <summary>When the account became a member; null for a member from before it was kept.</summary>
    public DateTimeOffset? JoinedAt { get; set; }
}
