using KungFood.Contracts;
using KungFood.Domain.RecipePhotos;

namespace KungFood.Web.Mapping;

internal static class RecipePhotoMapping
{
    public static RecipePhotoDetail ToDetail(this RecipePhoto photo) =>
        new(
            photo.State switch
            {
                RecipePhotoState.Ready => PhotoState.Ready,
                RecipePhotoState.Failed => PhotoState.Failed,
                _ => PhotoState.Processing,
            },
            photo.Width,
            photo.Height,
            photo.Placeholder,
            photo.Id.ToString("N"),
            [
                .. photo
                    .Variants.Where(v => v.Format == PhotoVariantFormat.Avif)
                    .OrderBy(v => v.Edge)
                    .Select(v => new PhotoVariantDetail(v.Edge, v.Width, v.Height)),
            ],
            photo.Failure is { } failure ? DescribePhotoFailure(failure) : null
        );

    internal static string DescribePhotoFailure(RecipePhotoFailure failure) =>
        failure switch
        {
            RecipePhotoFailure.Unsupported =>
                "The photo uses a feature that cannot be read. Try another photo.",
            RecipePhotoFailure.TooLarge =>
                "The photo has too many pixels to prepare. Try a smaller photo.",
            RecipePhotoFailure.Unavailable =>
                "The photo could not be prepared just now. Try again, or try another photo.",
            _ => "The photo is damaged and could not be read. Try another photo.",
        };
}
