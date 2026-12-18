namespace KungFood.Domain.Recipes;

/// <summary>One ingredient line of recipe <paramref name="RecipeId"/> that uses recipe <paramref name="SubRecipeId"/>.</summary>
public sealed record SubRecipeLink(Guid RecipeId, Guid SubRecipeId);
