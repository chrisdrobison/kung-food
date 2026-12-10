using KungFood.Domain.Blobs;

namespace KungFood.Domain.Archives;

/// <summary>
/// One archive being brought into a household. <paramref name="Blob"/> is the kept upload, cleared when the work ends.
/// <paramref name="RecipesTotal"/> and <paramref name="RecipesDone"/> are the progress. <paramref name="Failure"/> is set only when failed
/// and <paramref name="Summary"/> only when done.
/// </summary>
public sealed record ArchiveRestore(
    Guid Id,
    Guid StartedBy,
    DateTimeOffset StartedAt,
    string? FileName,
    long Size,
    ArchiveRestoreStatus Status,
    BlobId? Blob,
    int RecipesTotal = 0,
    int RecipesDone = 0,
    DateTimeOffset? FinishedAt = null,
    ArchiveProblem? Failure = null,
    ArchiveRestoreSummary? Summary = null
);
