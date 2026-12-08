namespace KungFood.Domain.Recipes;

/// <summary>What a list of recipes shows of each one.</summary>
public sealed record RecipeListing(Guid Id, string Title, DateTimeOffset CreatedAt);
