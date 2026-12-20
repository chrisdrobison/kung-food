namespace KungFood.DataSources.Postgres.Admin;

public sealed class SignUpInvite
{
    public Guid Id { get; set; }

    public byte[] TokenHash { get; set; } = [];

    public string? Email { get; set; }

    public Guid CreatedBy { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? UsedAt { get; set; }

    public Guid? UsedBy { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }
}
