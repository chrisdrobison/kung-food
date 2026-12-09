namespace KungFood.DataSources.Postgres.Imports;

// Quantity parts are decimal strings: a JSON number would round a numerator beyond what a double holds.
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
