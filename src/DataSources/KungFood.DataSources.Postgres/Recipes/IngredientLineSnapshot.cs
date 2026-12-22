namespace KungFood.DataSources.Postgres.Recipes;

/// <summary>An ingredient line as stored in a version's JSON, quantities as decimal strings.</summary>
internal sealed record IngredientLineSnapshot(
    Guid Id,
    string Text,
    string? Numerator,
    string? Denominator,
    string? NumeratorTo,
    string? DenominatorTo,
    string? Unit,
    string? Food,
    string? Note,
    Guid? SubRecipeId = null
);
