using KungFood.Domain.Models;

namespace KungFood.Domain.Imports;

/// <summary>What a file with no text offers a model to read: the page count of a PDF (the PDF itself is sent), or the pictures of a Word file in document order.</summary>
public sealed record DocumentPictures(int Pages, IReadOnlyList<ModelAttachment> Images)
{
    /// <summary>The failure to give when the file is over what one call may read, else null. Nothing is cut to fit.</summary>
    public ImportFailure? OverLimit =>
        Pages > ImportRules.ScanMaxPages ? ImportFailure.TooManyPages
        : Images.Count > ImportRules.ScanMaxImages ? ImportFailure.TooManyImages
        : null;
}
