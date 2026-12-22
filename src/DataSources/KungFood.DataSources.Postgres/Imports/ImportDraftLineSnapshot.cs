namespace KungFood.DataSources.Postgres.Imports;

/// <summary>A draft line as stored in JSON, with quantity parts as decimal strings.</summary>
internal sealed record ImportDraftLineSnapshot(
    string Text,
    string? Numerator,
    string? Denominator,
    string? NumeratorTo,
    string? DenominatorTo,
    string? Unit,
    string? Food,
    string? Note,
    bool Unsure,
    bool? SuggestedByAi = null,
    bool? Doubtful = null
);
