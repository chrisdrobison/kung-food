namespace KungFood.DataSources.Postgres.Accounts;

public sealed class AccountPassword
{
    public Guid AccountId { get; set; }

    public string Hash { get; set; } = "";

    public DateTimeOffset SetAt { get; set; }

    public int WrongAttempts { get; set; }

    public DateTimeOffset? LockedUntil { get; set; }
}
