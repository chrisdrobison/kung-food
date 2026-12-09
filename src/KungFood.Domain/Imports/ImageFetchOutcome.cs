using System.Diagnostics.CodeAnalysis;

namespace KungFood.Domain.Imports;

/// <summary>Either the image that was fetched or the reason it was not.</summary>
public sealed record ImageFetchOutcome
{
    private ImageFetchOutcome(FetchedImage? image, ImportFailure? failure)
    {
        Image = image;
        Failure = failure;
    }

    public FetchedImage? Image { get; }

    public ImportFailure? Failure { get; }

    [MemberNotNullWhen(true, nameof(Failure))]
    [MemberNotNullWhen(false, nameof(Image))]
    public bool IsFailed => Failure is not null;

    public static ImageFetchOutcome Fetched(FetchedImage image) => new(image, null);

    public static ImageFetchOutcome Failed(ImportFailure failure) => new(null, failure);
}
