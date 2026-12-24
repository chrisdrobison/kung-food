using KungFood.Domain.RecipePhotos;

namespace KungFood.Domain.Cookbooks;

/// <summary>A cookbook's picture: the recipe it comes from, that recipe's title and photo, and whether a member chose it.</summary>
public sealed record CookbookCover(Guid RecipeId, string Title, RecipePhoto? Photo, bool Chosen);
