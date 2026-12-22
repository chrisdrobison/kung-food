namespace KungFood.DataSources.Postgres.Imports;

/// <summary>An import draft as stored in JSON; members a row may lack are nullable.</summary>
internal sealed record ImportDraftSnapshot(
    string? Title,
    List<ImportDraftIngredientGroupSnapshot>? IngredientGroups,
    List<ImportDraftStepGroupSnapshot>? StepGroups,
    List<string>? Notes,
    string? Yield,
    TimeSpan? PrepTime,
    TimeSpan? CookTime,
    TimeSpan? TotalTime,
    string? ImageUrl,
    string? Author,
    string? SourceUrl,
    string? Method,
    bool HasName,
    bool HasIngredients,
    bool HasSteps,
    bool HasImage,
    bool? AiTitle = null,
    bool? AiIngredients = null,
    bool? AiSteps = null,
    List<string>? AiModels = null,
    bool? Unsplit = null,
    List<ImportDuplicateSnapshot>? Duplicates = null,
    List<string>? SuggestedTags = null
);
