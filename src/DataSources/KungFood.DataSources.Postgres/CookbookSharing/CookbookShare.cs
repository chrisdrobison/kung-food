using KungFood.Domain.CookbookSharing;

namespace KungFood.DataSources.Postgres.CookbookSharing;

public sealed class CookbookShare
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public Guid CookbookId { get; set; }

    public byte[] TokenHash { get; set; } = [];

    public Guid CreatedBy { get; set; }

    public CookbookShareRole Role { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }

    public Guid? SharedWithHouseholdId { get; set; }

    public Guid? AcceptedBy { get; set; }

    public DateTimeOffset? AcceptedAt { get; set; }
}
