namespace KungFood.DataSources.Postgres.Models;

public sealed class HouseholdModelKey
{
    public Guid HouseholdId { get; set; }

    /// <summary>The provider's name, kept as text so a row naming one this version does not know can still be read.</summary>
    public required string Provider { get; set; }

    public string? Region { get; set; }

    public string? Address { get; set; }

    public string? Model { get; set; }

    public byte[]? SealedKey { get; set; }

    public DateTimeOffset SavedAt { get; set; }
}
