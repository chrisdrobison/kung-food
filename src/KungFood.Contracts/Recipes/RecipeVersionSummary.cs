namespace KungFood.Contracts;

/// <summary>One save of a recipe in its history.</summary>
/// <param name="Version">The recipe's version after this save. Starts at 1.</param>
/// <param name="SavedBy">The id of the account that saved it.</param>
/// <param name="SavedByName">That account's display name, or null when the account no longer exists.</param>
/// <param name="SavedAt">When it was saved.</param>
public sealed record RecipeVersionSummary(
    int Version,
    Guid SavedBy,
    string? SavedByName,
    DateTimeOffset SavedAt
);
