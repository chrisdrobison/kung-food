namespace KungFood.Domain.Recipes;

/// <summary>What a recipe's history shows of each save. <paramref name="SavedByName"/> is null when the account is gone.</summary>
public sealed record RecipeVersionListing(
    int Version,
    Guid SavedBy,
    string? SavedByName,
    DateTimeOffset SavedAt
);
