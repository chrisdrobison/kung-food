namespace KungFood.DataSources.Postgres.Recipes;

/// <summary>A step as stored in a version; Links is null in older versions.</summary>
internal sealed record StepSnapshot(Guid Id, string Text, List<StepLinkSnapshot>? Links = null);
