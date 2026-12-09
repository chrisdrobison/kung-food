namespace KungFood.DataSources.Postgres.Imports;

internal sealed record ImportDraftIngredientGroupSnapshot(
    string? Name,
    List<ImportDraftLineSnapshot>? Lines
);
