using KungFood.Domain.Blobs;
using KungFood.Domain.Imports;

namespace KungFood.DataSources.Postgres.Imports;

internal static class ImportMapping
{
    public static Domain.Imports.Import ToDomain(this Import row) =>
        new(
            row.Id,
            row.SourceUrl is { } sourceUrl ? new Uri(sourceUrl) : null,
            row.Status,
            row.StartedBy,
            row.StartedAt,
            row.Failure,
            row.SnapshotBlobId is { } blob
                ? new PageSnapshot(
                    new BlobId(blob),
                    row.SnapshotFinalUrl is { } finalUrl ? new Uri(finalUrl) : null,
                    row.SnapshotFetchedAt!.Value,
                    row.SnapshotSha256!,
                    row.SnapshotContentType!,
                    row.SnapshotSize!.Value,
                    row.SnapshotCharset
                )
                : null,
            row.Draft is { } draft ? ImportDraftSnapshots.Read(draft) : null,
            row.RecipeId,
            row.RecipeDeletedAt,
            row.RecipeDeletedBy,
            row.SourceKind,
            FileName: row.FileName,
            ParentId: row.ParentId,
            PartIndex: row.PartIndex,
            PartTitle: row.PartTitle
        );

    public static Import ToRow(this Domain.Imports.Import import, Guid householdId) =>
        new()
        {
            HouseholdId = householdId,
            Id = import.Id,
            SourceUrl = import.SourceUrl?.AbsoluteUri,
            SourceKind = import.Kind,
            FileName = import.FileName,
            ParentId = import.ParentId,
            PartIndex = import.PartIndex,
            PartTitle = import.PartTitle,
            Status = import.Status,
            StartedBy = import.StartedBy,
            StartedAt = import.StartedAt,
            Failure = import.Failure,
            RecipeId = import.RecipeId,
            SnapshotBlobId = import.Snapshot?.Blob.Value,
            SnapshotFinalUrl = import.Snapshot?.FinalUrl?.AbsoluteUri,
            SnapshotFetchedAt = import.Snapshot?.FetchedAt,
            SnapshotSha256 = import.Snapshot?.Sha256,
            SnapshotContentType = import.Snapshot?.ContentType,
            SnapshotSize = import.Snapshot?.Size,
            SnapshotCharset = import.Snapshot?.Charset,
        };
}
