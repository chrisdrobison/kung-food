namespace KungFood.DataSources.Postgres.Recipes;

internal sealed record YieldSnapshot(
    string? Numerator,
    string? Denominator,
    string? NumeratorTo,
    string? DenominatorTo,
    string? Unit
);
