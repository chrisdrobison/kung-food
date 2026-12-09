using System.Diagnostics.CodeAnalysis;

namespace KungFood.Domain.Imports;

/// <summary>Either what a file with no text offers a model to read, or the reason it offers nothing.</summary>
public sealed record DocumentPicturesOutcome
{
    private DocumentPicturesOutcome(DocumentPictures? pictures, ImportFailure? failure)
    {
        Pictures = pictures;
        Failure = failure;
    }

    public DocumentPictures? Pictures { get; }

    public ImportFailure? Failure { get; }

    [MemberNotNullWhen(true, nameof(Failure))]
    [MemberNotNullWhen(false, nameof(Pictures))]
    public bool IsFailed => Failure is not null;

    public static DocumentPicturesOutcome Found(DocumentPictures pictures) => new(pictures, null);

    public static DocumentPicturesOutcome Failed(ImportFailure failure) => new(null, failure);
}
