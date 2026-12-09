namespace KungFood.Application.RecipePhotos;

/// <summary>Why a file was not taken as a recipe's photo.</summary>
public enum RecipePhotoReason
{
    /// <summary>The file has no bytes.</summary>
    Empty,

    /// <summary>The bytes are not a picture, or are a damaged one.</summary>
    NotAnImage,

    /// <summary>A picture, but not a JPEG, PNG, WebP or HEIC one, or with a feature the decoder does not handle.</summary>
    Unsupported,
}
