namespace KungFood.Domain.Cookbooks;

/// <summary>What a list of cookbooks shows of each one.</summary>
public sealed record CookbookListing(Guid Id, string Name, string? Description, int RecipeCount)
{
    public CookbookColour Colour { get; init; }

    /// <summary>Null when the cookbook holds no recipe.</summary>
    public CookbookCover? Cover { get; init; }

    /// <summary>The names of the households that have accepted the cookbook, by name.</summary>
    public IReadOnlyList<string> SharedWith { get; init; } = [];
}
