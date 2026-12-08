namespace KungFood.Domain.Recipes;

/// <summary>One stored save of a recipe: the version it made, who saved it and when.</summary>
public sealed record RecipeSave(int Version, Guid SavedBy, DateTimeOffset SavedAt);
