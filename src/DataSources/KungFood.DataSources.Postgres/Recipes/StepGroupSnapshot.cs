namespace KungFood.DataSources.Postgres.Recipes;

internal sealed record StepGroupSnapshot(Guid Id, string? Name, List<StepSnapshot> Steps);
