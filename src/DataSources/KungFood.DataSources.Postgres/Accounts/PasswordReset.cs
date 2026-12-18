namespace KungFood.DataSources.Postgres.Accounts;

public sealed class PasswordReset
{
    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    public byte[] TokenHash { get; set; } = [];

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? UsedAt { get; set; }
}
