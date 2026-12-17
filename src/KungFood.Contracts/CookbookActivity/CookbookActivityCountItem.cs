namespace KungFood.Contracts;

/// <summary>How much of a cookbook's activity is new for the signed-in person.</summary>
/// <param name="CookbookId">The cookbook's id. Another household's cookbook is one the household reads.</param>
/// <param name="NewCount">How many of the entries the activity lists are new for the signed-in person. Zero when none.</param>
public sealed record CookbookActivityCountItem(Guid CookbookId, int NewCount);
