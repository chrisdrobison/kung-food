using KungFood.Domain.Storage;

namespace KungFood.DataSources.Postgres.Storage;

public sealed class StoredBlob
{
    public Guid HouseholdId { get; set; }

    public Guid BlobId { get; set; }

    public long Bytes { get; set; }

    public BlobKind Kind { get; set; }

    public DateTimeOffset StoredAt { get; set; }
}
