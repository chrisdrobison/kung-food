namespace KungFood.DataSources.Postgres.Invitations;

public sealed class Invitation
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public byte[] TokenHash { get; set; } = [];

    public Guid CreatedBy { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? UsedAt { get; set; }

    public Guid? UsedBy { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }
}
