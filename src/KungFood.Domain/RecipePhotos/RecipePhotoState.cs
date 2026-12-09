namespace KungFood.Domain.RecipePhotos;

/// <summary>Where a recipe's photo stands.</summary>
public enum RecipePhotoState
{
    /// <summary>The original is kept and its variants are being made.</summary>
    Processing,

    /// <summary>The variants and the placeholder are made; the photo can be shown.</summary>
    Ready,

    /// <summary>The variants could not be made; <see cref="RecipePhoto.Failure"/> says why.</summary>
    Failed,
}
