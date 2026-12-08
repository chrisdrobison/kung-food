namespace KungFood.DataSources.Postgres.Recipes;

internal sealed record StepLinkSnapshot(Guid LineId, int Start, int Length);
