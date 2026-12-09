namespace KungFood.Domain.RecipePhotos;

/// <summary>Why a photo's variants could not be made.</summary>
public enum RecipePhotoFailure
{
    /// <summary>The picture is truncated or malformed past its header.</summary>
    Damaged,

    /// <summary>The picture uses a feature the decoder does not handle.</summary>
    Unsupported,

    /// <summary>The picture is over a pixel or edge limit.</summary>
    TooLarge,

    /// <summary>The blob store or the original in it could not be used; trying again with the same or another photo may work.</summary>
    Unavailable,
}
