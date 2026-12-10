using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>An archive being brought into a household.</summary>
/// <param name="Id">The restore's id.</param>
/// <param name="State">Where it stands.</param>
/// <param name="StartedAt">When the upload was accepted.</param>
/// <param name="RecipesTotal">How many recipe files the archive holds. Zero until the archive has been opened.</param>
/// <param name="RecipesDone">How many of them have been looked at.</param>
/// <param name="FileName">The name the upload arrived with. Absent when it had none.</param>
/// <param name="FinishedAt">When it ended. Present when the state is done or failed.</param>
/// <param name="Failure">Why it failed. Present only when the state is failed.</param>
/// <param name="Summary">What was added. Present only when the state is done.</param>
public sealed record ArchiveRestoreDetail(
    Guid Id,
    ArchiveRestoreState State,
    DateTimeOffset StartedAt,
    int RecipesTotal,
    int RecipesDone,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FileName = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        DateTimeOffset? FinishedAt = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        ArchiveRestoreFailureDetail? Failure = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        ArchiveRestoreSummaryDetail? Summary = null
);
