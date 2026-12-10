using KungFood.Domain.Archives;

namespace KungFood.DataSources.Postgres.ArchiveRestores;

public sealed class ArchiveRestore
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public Guid StartedBy { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public string? FileName { get; set; }

    public long Size { get; set; }

    public ArchiveRestoreStatus Status { get; set; }

    public Guid? BlobId { get; set; }

    public int RecipesTotal { get; set; }

    public int RecipesDone { get; set; }

    public DateTimeOffset? FinishedAt { get; set; }

    public ArchiveProblem? Failure { get; set; }

    public string? Summary { get; set; }
}
