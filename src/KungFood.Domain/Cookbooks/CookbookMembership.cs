namespace KungFood.Domain.Cookbooks;

/// <summary>That a cookbook holds a recipe.</summary>
public sealed record CookbookMembership(Guid RecipeId, Guid CookbookId);
