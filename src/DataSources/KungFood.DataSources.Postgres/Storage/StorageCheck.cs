using KungFood.Domain.Storage;

namespace KungFood.DataSources.Postgres.Storage;

public sealed class StorageCheck
{
    public Guid Id { get; set; }

    public StorageCheckKind Kind { get; set; }

    public DateTimeOffset RanAt { get; set; }

    public int ObjectsListed { get; set; }

    public int RowsAdded { get; set; }

    public int UnrecordedCount { get; set; }

    public long UnrecordedBytes { get; set; }

    public int MissingCount { get; set; }

    public long MissingBytes { get; set; }
}
