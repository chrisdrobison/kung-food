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
                ? new ImportSnapshot(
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
            DriveFileId: row.DriveFileId,
            ParentId: row.ParentId,
            PartIndex: row.PartIndex,
            PartTitle: row.PartTitle,
            FoundCount: row.FoundCount,
            Image: row.ImageState is { } state
                ? new ImportImage(
                    state,
                    row.ImageFailure,
                    row.ImageOriginalBlobId is { } original ? new BlobId(original) : null,
                    row.ImagePreviewBlobId is { } preview ? new BlobId(preview) : null,
                    row.ImageFormat,
                    row.ImageWidth ?? 0,
                    row.ImageHeight ?? 0
                )
                : null
        );

    public static Import ToRow(this Domain.Imports.Import import, Guid householdId) =>
        new()
        {
            HouseholdId = householdId,
            Id = import.Id,
            SourceUrl = import.SourceUrl?.AbsoluteUri,
            SourceKind = import.Kind,
            FileName = import.FileName,
            DriveFileId = import.DriveFileId,
            ParentId = import.ParentId,
            PartIndex = import.PartIndex,
            PartTitle = import.PartTitle,
            FoundCount = import.FoundCount,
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
            ImageState = import.Image?.State,
            ImageFailure = import.Image?.Failure,
            ImageOriginalBlobId = import.Image?.Original?.Value,
            ImagePreviewBlobId = import.Image?.Preview?.Value,
            ImageFormat = import.Image?.Format,
            ImageWidth = import.Image is { State: ImportImageState.Kept } kept ? kept.Width : null,
            ImageHeight = import.Image is { State: ImportImageState.Kept } kept2
                ? kept2.Height
                : null,
        };
}
