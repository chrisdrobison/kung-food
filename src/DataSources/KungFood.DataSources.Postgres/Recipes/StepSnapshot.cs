namespace KungFood.DataSources.Postgres.Recipes;

// Snapshots saved before links existed have no Links member; it reads as null.
internal sealed record StepSnapshot(Guid Id, string Text, List<StepLinkSnapshot>? Links = null);
