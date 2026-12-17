namespace KungFood.Domain.CookbookSharing;

/// <summary>What a list of the cookbooks shared with a household shows of each one.</summary>
public sealed record SharedCookbookListing(
    Guid Id,
    string Name,
    string? Description,
    int RecipeCount,
    string HouseholdName
);
