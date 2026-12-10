using System.Text.Json;
using KungFood.Domain.Archives;
using KungFood.Domain.Blobs;

namespace KungFood.DataSources.Postgres.ArchiveRestores;

internal static class ArchiveRestoreMapping
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string Write(ArchiveRestoreSummary summary) =>
        JsonSerializer.Serialize(summary, Options);

    public static Domain.Archives.ArchiveRestore ToDomain(this ArchiveRestore row) =>
        new(
            row.Id,
            row.StartedBy,
            row.StartedAt,
            row.FileName,
            row.Size,
            row.Status,
            row.BlobId is { } blob ? new BlobId(blob) : null,
            row.RecipesTotal,
            row.RecipesDone,
            row.FinishedAt,
            row.Failure,
            row.Summary is { } summary
                ? JsonSerializer.Deserialize<ArchiveRestoreSummary>(summary, Options)
                : null
        );

    public static ArchiveRestore ToRow(
        this Domain.Archives.ArchiveRestore restore,
        Guid householdId
    ) =>
        new()
        {
            HouseholdId = householdId,
            Id = restore.Id,
            StartedBy = restore.StartedBy,
            StartedAt = restore.StartedAt,
            FileName = restore.FileName,
            Size = restore.Size,
            Status = restore.Status,
            BlobId = restore.Blob?.Value,
            RecipesTotal = restore.RecipesTotal,
            RecipesDone = restore.RecipesDone,
            FinishedAt = restore.FinishedAt,
            Failure = restore.Failure,
            Summary = restore.Summary is { } summary ? Write(summary) : null,
        };
}
