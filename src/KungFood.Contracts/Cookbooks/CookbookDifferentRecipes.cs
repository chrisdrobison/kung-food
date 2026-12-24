namespace KungFood.Contracts;

/// <summary>Recipes that look alike but are not the same dish.</summary>
/// <param name="RecipeIds">2 to 50 recipes of the cookbook, each once.</param>
/// <param name="Different">True remembers that every two of them are different; false forgets it.</param>
public sealed record CookbookDifferentRecipes(IReadOnlyList<Guid>? RecipeIds, bool Different);
