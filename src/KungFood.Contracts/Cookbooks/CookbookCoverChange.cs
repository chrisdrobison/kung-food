namespace KungFood.Contracts;

/// <summary>Which recipe a cookbook's picture comes from.</summary>
/// <param name="RecipeId">A recipe in the cookbook. Null or omitted goes back to the first with a photo.</param>
public sealed record CookbookCoverChange(Guid? RecipeId);
