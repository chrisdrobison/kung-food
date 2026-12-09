namespace KungFood.Contracts;

/// <summary>A recipe's photo. It is kept beside the recipe and is not part of its versions.</summary>
/// <param name="State">Processing while the sized copies are made, then ready, or failed.</param>
/// <param name="Width">The width in pixels of the upright photo, to reserve its space.</param>
/// <param name="Height">The height in pixels of the upright photo.</param>
/// <param name="Placeholder">A blurhash of the photo; null until the state is ready.</param>
/// <param name="Version">A token that changes when the photo does. Send it as <c>?v=</c> when asking for an image so a cached copy is never stale.</param>
/// <param name="Variants">The sizes available, smallest first; empty until the state is ready.</param>
/// <param name="FailureReason">A sentence saying why the photo could not be prepared; null unless the state is failed.</param>
public sealed record RecipePhotoDetail(
    PhotoState State,
    int Width,
    int Height,
    string? Placeholder,
    string Version,
    IReadOnlyList<PhotoVariantDetail> Variants,
    string? FailureReason
);
