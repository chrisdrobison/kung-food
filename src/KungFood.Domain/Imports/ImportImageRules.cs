using KungFood.Domain.RecipePhotos;

namespace KungFood.Domain.Imports;

/// <summary>What a page's photo may be to be kept with an import.</summary>
public static class ImportImageRules
{
    /// <summary>The most bytes fetched for a photo; the same limit as a recipe's photo.</summary>
    public const long MaxBytes = RecipePhotoRules.MaxBytes;

    /// <summary>A picture whose longest edge is shorter than this is not treated as the page's photo.</summary>
    public const int MinEdge = 200;

    /// <summary>The longest edge of the preview kept for the review screen.</summary>
    public const int PreviewEdge = 640;

    /// <summary>WebP quality of the preview.</summary>
    public const int PreviewQuality = RecipePhotoRules.WebPQuality;

    public const string PreviewContentType = "image/webp";

    /// <summary>
    /// The address to fetch: the image address resolved against the page's final address, which must then be <c>http</c> or
    /// <c>https</c> with a host and no user-info. Null otherwise, so a <c>data:</c> address is never fetched.
    /// </summary>
    public static Uri? AddressOf(string? imageUrl, Uri pageUrl) =>
        imageUrl?.Trim() is { Length: > 0 and <= ImportRules.UrlMaxLength } text
        && Uri.TryCreate(pageUrl, text, out var address)
        && address.Scheme is "http" or "https"
        && address.UserInfo.Length == 0
        && address.Host.Length > 0
            ? address
            : null;

    /// <summary>The reason a failed fetch gives, in the photo's terms.</summary>
    public static ImportImageFailure FailureOf(ImportFailure failure) =>
        failure switch
        {
            ImportFailure.BlockedAddress => ImportImageFailure.BlockedAddress,
            ImportFailure.NotAllowedByRobots => ImportImageFailure.NotAllowedByRobots,
            ImportFailure.TooLarge => ImportImageFailure.TooLarge,
            ImportFailure.TimedOut => ImportImageFailure.TimedOut,
            ImportFailure.BadStatus => ImportImageFailure.BadStatus,
            ImportFailure.NotAWebPage => ImportImageFailure.NotAnImage,
            _ => ImportImageFailure.Unreachable,
        };
}
