using KungFood.Domain.Images;
using KungFood.Domain.Imports;

namespace KungFood.DataSources.Postgres.Imports;

public sealed class Import
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public string? SourceUrl { get; set; }

    public ImportSourceKind SourceKind { get; set; }

    public string? FileName { get; set; }

    public string? DriveFileId { get; set; }

    public ImportStatus Status { get; set; }

    public Guid StartedBy { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public ImportFailure? Failure { get; set; }

    public Guid? SnapshotBlobId { get; set; }

    public string? SnapshotFinalUrl { get; set; }

    public DateTimeOffset? SnapshotFetchedAt { get; set; }

    public string? SnapshotSha256 { get; set; }

    public string? SnapshotContentType { get; set; }

    public long? SnapshotSize { get; set; }

    public string? SnapshotCharset { get; set; }

    public string? Draft { get; set; }

    public Guid? RecipeId { get; set; }

    public DateTimeOffset? RecipeDeletedAt { get; set; }

    public Guid? RecipeDeletedBy { get; set; }

    public Guid? ParentId { get; set; }

    public int? PartIndex { get; set; }

    public string? PartTitle { get; set; }

    public int? FoundCount { get; set; }

    public ImportImageState? ImageState { get; set; }

    public ImportImageFailure? ImageFailure { get; set; }

    public Guid? ImageOriginalBlobId { get; set; }

    public Guid? ImagePreviewBlobId { get; set; }

    public ImageFormat? ImageFormat { get; set; }

    public int? ImageWidth { get; set; }

    public int? ImageHeight { get; set; }
}
