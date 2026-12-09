using FluentResults;

namespace KungFood.Application.RecipePhotos;

public sealed class RecipePhotoInvalid(RecipePhotoReason reason)
    : Error("the file is not a JPEG, PNG, WebP or HEIC photo")
{
    public RecipePhotoReason Reason { get; } = reason;
}
