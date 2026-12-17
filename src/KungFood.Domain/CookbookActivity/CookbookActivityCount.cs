namespace KungFood.Domain.CookbookActivity;

/// <summary>How many of a cookbook's entries are new for the caller.</summary>
public sealed record CookbookActivityCount(Guid CookbookId, int NewCount);
