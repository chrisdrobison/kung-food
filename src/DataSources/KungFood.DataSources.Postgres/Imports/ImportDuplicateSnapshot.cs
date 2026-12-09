namespace KungFood.DataSources.Postgres.Imports;

internal sealed record ImportDuplicateSnapshot(Guid RecipeId, string Title, string Reason);
