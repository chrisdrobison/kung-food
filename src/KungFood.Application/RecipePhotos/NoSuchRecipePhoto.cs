using FluentResults;

namespace KungFood.Application.RecipePhotos;

public sealed class NoSuchRecipePhoto() : Error("the recipe has no such photo");
