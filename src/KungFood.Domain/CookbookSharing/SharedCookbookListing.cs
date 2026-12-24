using KungFood.Domain.Cookbooks;

namespace KungFood.Domain.CookbookSharing;

/// <summary>What a list of the cookbooks shared with a household shows of each one.</summary>
public sealed record SharedCookbookListing(
    Guid Id,
    string Name,
    string? Description,
    int RecipeCount,
    string HouseholdName
)
{
    public CookbookColour Colour { get; init; }

    /// <summary>Null when the cookbook holds no recipe.</summary>
    public CookbookCover? Cover { get; init; }
}
