namespace KungFood.Application.PublicCookbooks;

/// <summary>Reads a recipe of the cookbook a public link opens. <paramref name="Origin"/> is the site's own address, for the photo's address in the recipe's JSON-LD.</summary>
public sealed record ReadPublicRecipe(string? Token, Guid RecipeId, string Origin);
