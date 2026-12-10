namespace KungFood.DataSources.Postgres.Imports;

// Members are nullable where a later version may add them or an older row may lack them; the reader supplies the default.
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
