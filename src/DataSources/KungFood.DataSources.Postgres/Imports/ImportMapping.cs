using KungFood.Domain.Blobs;
using KungFood.Domain.Imports;

namespace KungFood.DataSources.Postgres.Imports;

internal static class ImportMapping
{
    public static Domain.Imports.Import ToDomain(this Import row) =>
        new(
            row.Id,
            new Uri(row.SourceUrl),
            row.Status,
            row.StartedBy,
            row.StartedAt,
            row.Failure,
            row.SnapshotBlobId is { } blob
                ? new PageSnapshot(
                    new BlobId(blob),
                    new Uri(row.SnapshotFinalUrl!),
                    row.SnapshotFetchedAt!.Value,
                    row.SnapshotSha256!,
                    row.SnapshotContentType!,
                    row.SnapshotSize!.Value,
                    row.SnapshotCharset
                )
                : null,
            row.Draft is { } draft ? ImportDraftSnapshots.Read(draft) : null,
            row.RecipeId,
            row.UndoneAt,
            row.UndoneBy
        );

    public static Import ToRow(this Domain.Imports.Import import, Guid householdId) =>
        new()
        {
            HouseholdId = householdId,
            Id = import.Id,
            SourceUrl = import.SourceUrl.AbsoluteUri,
            Status = import.Status,
            StartedBy = import.StartedBy,
            StartedAt = import.StartedAt,
            Failure = import.Failure,
            RecipeId = import.RecipeId,
        };
}
