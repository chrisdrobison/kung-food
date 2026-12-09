using FluentResults;

namespace KungFood.Application.RecipePhotos;

public sealed class RecipePhotoTooLarge() : Error("the photo is larger than the limit");
