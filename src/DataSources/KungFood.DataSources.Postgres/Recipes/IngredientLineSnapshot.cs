namespace KungFood.DataSources.Postgres.Recipes;

// Quantity parts are decimal strings: a JSON number would round a numerator beyond what a double holds.
internal sealed record IngredientLineSnapshot(
    Guid Id,
    string Text,
    string? Numerator,
    string? Denominator,
    string? NumeratorTo,
    string? DenominatorTo,
    string? Unit,
    string? Food,
    string? Note
);
