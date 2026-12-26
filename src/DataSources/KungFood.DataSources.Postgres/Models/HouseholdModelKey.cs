using KungFood.Domain.Models;

namespace KungFood.DataSources.Postgres.Models;

public sealed class HouseholdModelKey
{
    public Guid HouseholdId { get; set; }

    public HouseholdModelProvider Provider { get; set; }

    public string? Region { get; set; }

    public string? Address { get; set; }

    public byte[]? SealedKey { get; set; }

    public DateTimeOffset SavedAt { get; set; }
}
