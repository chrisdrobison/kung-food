namespace KungFood.DataSources.Postgres.AccessTokens;

public sealed class AccessToken
{
    public Guid Id { get; set; }

    public Guid HouseholdId { get; set; }

    public Guid AccountId { get; set; }

    public string Name { get; set; } = "";

    public byte[] SecretHash { get; set; } = [];

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? LastUsedAt { get; set; }

    public int Permissions { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }
}
