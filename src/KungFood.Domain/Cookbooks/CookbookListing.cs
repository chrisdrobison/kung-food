namespace KungFood.Domain.Cookbooks;

/// <summary>What a list of cookbooks shows of each one.</summary>
public sealed record CookbookListing(Guid Id, string Name, string? Description, int RecipeCount);
